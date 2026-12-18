using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Quizzes;
using StudyForge.Application.Reviews;
using StudyForge.Application.Statistics;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;
using StudyForge.Domain.Quizzes;
using StudyForge.Domain.Reviews;
using StudyForge.Domain.Statistics;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Api.IntegrationTests.Statistics;

/// <summary>Statistics over fixed datasets; expected values are worked out by hand in the comments.</summary>
public sealed class StatsEndpointsTests : IClassFixture<StudyForgeApiFactory>, IDisposable
{
    /// <summary>Monday noon UTC; Kyiv (13:00 → 15:00 local) changed its clocks the night before.</summary>
    private static readonly DateTimeOffset Now = Utc(3, 30, 12, 0);

    private readonly MutableClock _clock = new();
    private readonly WebApplicationFactory<Program> _app;

    public StatsEndpointsTests(StudyForgeApiFactory factory) =>
        _app = factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IClock>(_clock)));

    public void Dispose() => _app.Dispose();

    private static DateTimeOffset Utc(int month, int day, int hour, int minute) => new(2026, month, day, hour, minute, 0, TimeSpan.Zero);

    private static Task<StatsOverviewDto?> Overview(StudentClient student, string query = "") =>
        student.GetAsync<StatsOverviewDto>($"/api/stats/overview?{query}");

    private static DayActivityDto Day(int day, int reviews, int remembered) => new(new DateOnly(2026, 3, day), reviews, remembered);

    /// <summary>Registers at the real time (tokens are checked against it), then moves the clock to the fixed date.</summary>
    private async Task<StudentClient> StudentAsync()
    {
        _clock.Set(DateTimeOffset.UtcNow);
        var student = await StudentClient.RegisterAsync(_app);
        _clock.Set(Now);
        return student;
    }

    private static Task<CardDto> CardAsync(StudentClient student, DeckDto deck, string question = "Q") =>
        student.CreateCardAsync(deck.Id, new BasicCardContent(question, "right"));

    private async Task DbAsync(Func<StudyForgeDbContext, Task> work)
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>();
        await work(db);
        await db.SaveChangesAsync();
    }

    private Task LogAsync(StudentClient student, Guid deckId, Guid cardId, params (DateTimeOffset At, int Grade)[] reviews) => DbAsync(db =>
    {
        foreach (var (at, grade) in reviews)
        {
            var state = ReviewState.StartFor(cardId, at);
            var outcome = state.Apply(new Sm2Scheduler(), ReviewGrade.From(grade), at, StudyCalendar.Utc);
            db.ReviewLogs.Add(ReviewLog.Record(state, deckId, student.UserId, ReviewGrade.From(grade), outcome, ReviewSchedulerKind.Sm2, 2000, at));
        }

        return Task.CompletedTask;
    });

    private Task QuizAsync(StudentClient student, Guid deckId, Guid cardId, DateTimeOffset start, DateTimeOffset? end, int right, int questions) => DbAsync(async db =>
    {
        var card = await db.Cards.SingleAsync(c => c.Id == cardId);
        var quiz = Quiz.Create(deckId, student.UserId, [.. Enumerable.Range(0, questions).Select(_ => card.CreateQuizQuestion(new Random(1)))], start);
        quiz.Start(start);
        foreach (var question in quiz.Questions.Take(right))
        {
            quiz.SaveAnswer(question.Id, ["right"], start);
        }

        if (end is { } finished)
        {
            quiz.Submit(finished);
            quiz.Grade(finished);
        }
        else
        {
            quiz.Abandon(start.AddMinutes(5));
        }

        db.Quizzes.Add(quiz);
    });

    /// <summary>Five reviews around Kyiv midnights, before (+02:00) and after (+03:00) the clock change on 29 March.</summary>
    private async Task<(StudentClient Student, DeckDto A, DeckDto B, CardDto CardA, CardDto CardB)> MidnightDatasetAsync()
    {
        var student = await StudentAsync();
        var a = await student.CreateDeckAsync("A");
        var b = await student.CreateDeckAsync("B");
        var cardA = await CardAsync(student, a);
        var cardB = await CardAsync(student, b);
        await LogAsync(student, a.Id, cardA.Id, (Utc(3, 27, 21, 59), 4), (Utc(3, 27, 22, 0), 1), (Utc(3, 28, 22, 30), 3));
        await LogAsync(student, b.Id, cardB.Id, (Utc(3, 29, 20, 59), 5), (Utc(3, 29, 21, 0), 2));
        return (student, a, b, cardA, cardB);
    }

    [Fact]
    public async Task NewStudent_GetsZeroesAndUnknowns_NotInventedNumbers()
    {
        var student = await StudentAsync();

        var stats = (await Overview(student))!;

        stats.HasHistory.Should().BeFalse();
        stats.From.Should().Be(new DateOnly(2026, 3, 1));
        stats.To.Should().Be(new DateOnly(2026, 3, 30));
        stats.Days.Should().HaveCount(30).And.OnlyContain(d => d.Reviews == 0);
        stats.Streak.Should().Be(new StudyStreak(0, 0, false));
        stats.Due.Should().Be(new DueDto(0, 0, 0, 0));
        stats.Reviews.AccuracyPercent.Should().BeNull();
        stats.Cards.MasteryPercent.Should().BeNull();
        stats.Quizzes.Should().Be(new QuizTotalsDto(0, 0, 0, null, null));
        stats.Decks.Should().BeEmpty();
        (await student.GetAsync<HeatmapDto>("/api/stats/heatmap"))!.Days.Should().BeEmpty();
        (await student.GetAsync<List<WeakTopicDto>>("/api/stats/weak-topics")).Should().BeEmpty();
    }

    [Fact]
    public async Task Reviews_AreCountedOnTheStudentsCalendarDay()
    {
        var (student, _, _, _, _) = await MidnightDatasetAsync();

        var kyiv = (await Overview(student, "days=4&timeZone=Europe/Kyiv"))!;
        kyiv.Days.Should().Equal(Day(27, 1, 1), Day(28, 1, 0), Day(29, 2, 2), Day(30, 1, 0));
        kyiv.Streak.Should().Be(new StudyStreak(4, 4, true));
        kyiv.Reviews.Should().BeEquivalentTo(new { Total = 5, Remembered = 3, AccuracyPercent = 60, StudyDays = 4, ElapsedMs = 10_000L });
        kyiv.Reviews.ByGrade.Should().Equal(new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 1, [3] = 1, [4] = 1, [5] = 1 });

        var utc = (await Overview(student, "days=4"))!;
        utc.Days.Should().Equal(Day(27, 2, 1), Day(28, 1, 1), Day(29, 2, 1), Day(30, 0, 0));
        utc.Streak.Should().Be(new StudyStreak(3, 3, false));

        var heatmap = (await student.GetAsync<HeatmapDto>("/api/stats/heatmap?timeZone=Europe/Kyiv"))!;
        heatmap.Days.Should().Equal(Day(27, 1, 1), Day(28, 1, 0), Day(29, 2, 2), Day(30, 1, 0));
        heatmap.From.Should().Be(new DateOnly(2026, 3, 30).AddDays(-181));
    }

    [Fact]
    public async Task PeriodAndDeckFilters_LimitReviews_ButNotTheStreak()
    {
        var (student, a, _, _, _) = await MidnightDatasetAsync();

        // Kyiv 28–30 March: grades 1, 3, 5, 2 → 2 of 4.
        var period = (await Overview(student, "days=3&timeZone=Europe/Kyiv"))!;
        period.Reviews.Should().BeEquivalentTo(new { Total = 4, Remembered = 2, AccuracyPercent = 50 });
        period.Decks.Select(d => (d.Title, d.Reviews, d.AccuracyPercent)).Should().Equal(("A", 2, 50), ("B", 2, 50));

        // Deck A over 30 days: grades 4, 1, 3 → 2 of 3.
        var deck = (await Overview(student, $"deckId={a.Id}&timeZone=Europe/Kyiv"))!;
        deck.Reviews.Should().BeEquivalentTo(new { Total = 3, Remembered = 2, AccuracyPercent = 67 });
        deck.Decks.Should().ContainSingle().Which.Title.Should().Be("A");
        deck.Streak.Current.Should().Be(4);

        (await Overview(student, "days=1&timeZone=Europe/Kyiv"))!.Reviews.Total.Should().Be(1);
    }

    [Fact]
    public async Task History_SurvivesDeletedCardsAndDecks()
    {
        var (student, a, b, cardA, _) = await MidnightDatasetAsync();

        (await student.Http.DeleteAsync($"/api/cards/{cardA.Id}")).EnsureSuccessStatusCode();
        var afterCard = (await Overview(student, "timeZone=Europe/Kyiv"))!;
        afterCard.Reviews.Total.Should().Be(5);
        afterCard.Decks.Single(d => d.Id == a.Id).Should().BeEquivalentTo(new { Reviews = 3, AccuracyPercent = 67 });
        afterCard.Cards.Total.Should().Be(1);

        (await student.Http.DeleteAsync($"/api/decks/{b.Id}")).EnsureSuccessStatusCode();
        var afterDeck = (await Overview(student, "timeZone=Europe/Kyiv"))!;
        afterDeck.Reviews.Total.Should().Be(5);
        afterDeck.Streak.Current.Should().Be(4);
        afterDeck.Decks.Should().ContainSingle().Which.Id.Should().Be(a.Id);
    }

    [Fact]
    public async Task ArchivedDecks_KeepTheirHistory_ButLeaveCurrentCardsAndDue()
    {
        var (student, _, b, _, _) = await MidnightDatasetAsync();
        (await student.PostAsync($"/api/decks/{b.Id}/archive")).EnsureSuccessStatusCode();

        var all = (await Overview(student))!;
        all.Reviews.Total.Should().Be(5);
        all.Cards.Total.Should().Be(1);
        all.Due.NewCards.Should().Be(1);
        all.Decks.Select(d => (d.Title, d.IsArchived)).Should().Equal(("A", false), ("B", true));

        var archived = (await Overview(student, $"deckId={b.Id}"))!;
        archived.Reviews.Total.Should().Be(2);
        archived.Cards.Total.Should().Be(1, "the student asked for this deck");
        archived.Due.Should().Be(new DueDto(0, 0, 0, 0));
    }

    [Fact]
    public async Task CardStates_MasteryAndDue()
    {
        var student = await StudentAsync();
        var deck = await student.CreateDeckAsync();
        // Intervals 30 and 25 days → Mature, 3 → Learning; two New; one suspended; one draft and one rejected.
        // Due (UTC): yesterday, today 23:59, in 6 days 23:59 (last day of the week), in 7 days 00:00.
        await AddCard(interval: 30, due: Now.AddDays(-1));
        await AddCard(interval: 25, due: Utc(3, 30, 23, 59));
        await AddCard(interval: 3, due: Utc(4, 5, 23, 59));
        await AddCard(interval: 3, due: Utc(4, 6, 0, 0));
        await AddCard();
        await AddCard();
        await AddCard(after: c => c.Suspend(Now));
        await AddCard(CardOrigin.Rule);
        await AddCard(CardOrigin.Rule, after: c => c.Reject(Now));

        var stats = (await Overview(student))!;

        // 2 mature of 2 + 2 + 2 = 33.3 %.
        stats.Cards.Should().Be(new CardProgressDto(2, 2, 2, 6, 1, 33));
        stats.Due.Should().Be(new DueDto(4, 2, 2, 3));
        var queue = (await student.GetAsync<ReviewQueueDto>("/api/reviews/due"))!;
        queue.Cards.Should().HaveCount(stats.Due.Today, "the dashboard must agree with the review queue");

        Task AddCard(CardOrigin origin = CardOrigin.Manual, int interval = 0, DateTimeOffset? due = null, Action<Card>? after = null) => DbAsync(db =>
        {
            var card = BasicCard.Create(deck.Id, origin, "Q", "A", null, Now);
            db.Cards.Add(card);
            if (due is { } at)
            {
                card.RecordReview(interval, false, Now);
                // A first review gives a one-day interval, so this state is due exactly at the wanted time.
                var state = ReviewState.StartFor(card.Id, at.AddDays(-1));
                state.Apply(new Sm2Scheduler(), ReviewGrade.Good, at.AddDays(-1), StudyCalendar.Utc);
                db.ReviewStates.Add(state);
            }

            after?.Invoke(card);
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task Quizzes_OnlyCompletedOnesOfThePeriodCount()
    {
        var student = await StudentAsync();
        var deck = await student.CreateDeckAsync("A");
        var other = await student.CreateDeckAsync("B");
        var card = await CardAsync(student, deck);
        var otherCard = await CardAsync(student, other);
        // Seven UTC days: 24–30 March.
        await QuizAsync(student, deck.Id, card.Id, Utc(3, 23, 1, 0), Utc(3, 24, 0, 0), right: 2, questions: 3); // finished on the first instant
        await QuizAsync(student, other.Id, otherCard.Id, Utc(3, 30, 8, 0), Utc(3, 30, 9, 0), right: 1, questions: 8);
        await QuizAsync(student, deck.Id, card.Id, Utc(3, 23, 22, 0), Utc(3, 23, 23, 59), right: 5, questions: 5); // too early
        await QuizAsync(student, deck.Id, card.Id, Utc(3, 29, 8, 0), null, right: 4, questions: 4); // abandoned
        (await student.PostAsync($"/api/decks/{deck.Id}/quizzes", new CreateQuizRequest(1))).EnsureSuccessStatusCode(); // in progress

        var stats = (await Overview(student, "days=7"))!;

        // (2 + 1) of (3 + 8) = 27.3 %, not the average of 67 % and 13 %.
        stats.Quizzes.Should().Be(new QuizTotalsDto(2, 11, 3, 27, 67));
        stats.QuizAttempts.Select(a => (a.DeckTitle, a.Percent)).Should().Equal(("A", 67), ("B", 13));
        stats.Decks.Select(d => (d.Quizzes, d.QuizAccuracyPercent)).Should().Equal((1, 67), (1, 13));
        stats.Reviews.Total.Should().Be(0, "a quiz is not a review");
        stats.Streak.Current.Should().Be(0);
        (await Overview(student, $"days=7&deckId={other.Id}"))!.Quizzes.Should().Be(new QuizTotalsDto(1, 8, 1, 13, 13));

        (await student.Http.DeleteAsync($"/api/cards/{card.Id}")).EnsureSuccessStatusCode();
        (await Overview(student, "days=7"))!.Quizzes.Completed.Should().Be(2, "results survive deleted cards");
    }

    [Fact]
    public async Task RealReview_IsCountedOnce_EvenWhenSubmittedTwice()
    {
        var student = await StudentAsync();
        var deck = await student.CreateDeckAsync();
        var card = await CardAsync(student, deck);

        var request = new SubmitReviewRequest(card.Id, 4, 1500);
        (await student.PostAsync("/api/reviews", request)).EnsureSuccessStatusCode();
        (await student.PostAsync("/api/reviews", request)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        var stats = (await Overview(student))!;
        stats.Reviews.Should().BeEquivalentTo(new { Total = 1, AccuracyPercent = 100, ElapsedMs = 1500L });
        stats.Decks.Single().Reviews.Should().Be(1);
        stats.Cards.Should().BeEquivalentTo(new { Learning = 1, New = 0 });
        stats.Streak.Should().Be(new StudyStreak(1, 1, true));
    }

    [Fact]
    public async Task WeakTopics_RankSectionsAndTagsByAverageGrade()
    {
        var student = await StudentAsync();
        var deck = await student.CreateDeckAsync("Cells", null, "bio", "exam");
        var strong = await student.CreateDeckAsync("Easy", null, "exam");
        var strongCard = await CardAsync(student, strong);
        var ids = await SectionCardsAsync(deck.Id, "Membrane", "Membrane", null, "Rare");
        // Two chunks of one section: 1, 1 and 5 → 7 / 3 = 2.33, 1 of 3 remembered.
        await LogAsync(student, deck.Id, ids[0], (Now.AddDays(-1), 1), (Now.AddDays(-2), 1));
        await LogAsync(student, deck.Id, ids[1], (Now.AddDays(-1), 5));
        // No heading, so the file name: 3, 3, 4 → 3.33.
        await LogAsync(student, deck.Id, ids[2], (Now.AddDays(-1), 3), (Now.AddDays(-2), 3), (Now.AddDays(-3), 4));
        // Too few reviews to judge; old reviews are outside the period.
        await LogAsync(student, deck.Id, ids[3], (Now.AddDays(-1), 1), (Now.AddDays(-2), 1), (Now.AddDays(-40), 1));
        // Deck tag "bio": 7 + 10 + 2 = 19 over 8 = 2.375 → 2.38. "exam" adds 10 × 5: 69 over 18 = 3.83.
        await LogAsync(student, strong.Id, strongCard.Id, [.. Enumerable.Range(1, 10).Select(i => (Now.AddHours(-i), 5))]);

        var topics = (await student.GetAsync<List<WeakTopicDto>>("/api/stats/weak-topics"))!;
        topics.Select(t => (t.Kind, t.Name, t.Reviews, t.AverageGrade)).Should().Equal(
            (TopicKind.Section, "Membrane", 3, 2.33),
            (TopicKind.Tag, "bio", 8, 2.38),
            (TopicKind.Section, "cells.pdf", 3, 3.33),
            (TopicKind.Tag, "exam", 18, 3.83));
        topics[0].Should().BeEquivalentTo(new { DeckId = deck.Id, DeckTitle = "Cells", AccuracyPercent = 33 });

        (await student.GetAsync<List<WeakTopicDto>>($"/api/stats/weak-topics?deckId={strong.Id}")).Should().BeEmpty();
        (await student.PostAsync($"/api/decks/{deck.Id}/archive")).EnsureSuccessStatusCode();
        (await student.GetAsync<List<WeakTopicDto>>("/api/stats/weak-topics")).Should().BeEmpty("archived decks are not studied");
    }

    private async Task<List<Guid>> SectionCardsAsync(Guid deckId, params string?[] headings)
    {
        var ids = new List<Guid>();
        await DbAsync(db =>
        {
            var id = Guid.NewGuid();
            db.Documents.Add(Document.Create(id, deckId, "cells.pdf", DocumentFileType.Pdf, false, 10, $"{deckId:N}/{id:N}.pdf", Now));
            foreach (var (heading, order) in headings.Select((h, i) => (h, i)))
            {
                var chunk = Chunk.Create(id, order, new ChunkText(heading, "Text", 1));
                var card = BasicCard.Create(deckId, CardOrigin.Rule, "Q", "A", null, Now);
                card.SetSource(GenerationProvider.RuleBased, null, chunk.Id);
                card.Accept(Now);
                db.Chunks.Add(chunk);
                db.Cards.Add(card);
                ids.Add(card.Id);
            }

            return Task.CompletedTask;
        });
        return ids;
    }

    [Fact]
    public async Task OtherStudents_AreInvisible()
    {
        var (owner, a, _, cardA, _) = await MidnightDatasetAsync();
        await QuizAsync(owner, a.Id, cardA.Id, Utc(3, 29, 8, 0), Utc(3, 29, 9, 0), right: 1, questions: 1);
        var intruder = await StudentAsync();

        var stats = (await Overview(intruder))!;
        stats.HasHistory.Should().BeFalse();
        stats.Reviews.Total.Should().Be(0);
        stats.Quizzes.Completed.Should().Be(0);
        stats.Streak.Longest.Should().Be(0);
        stats.Due.Today.Should().Be(0);
        foreach (var endpoint in new[] { "overview", "heatmap", "weak-topics" })
        {
            (await intruder.Http.GetAsync($"/api/stats/{endpoint}?deckId={a.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await _app.CreateClient().GetAsync($"/api/stats/{endpoint}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [Theory]
    [InlineData("days=0", "days")]
    [InlineData("days=366", "days")]
    [InlineData("days=abc", "days")]
    [InlineData("timeZone=Mars/Olympus", "timeZone")]
    [InlineData("timeZone=../../etc/passwd", "timeZone")]
    public async Task InvalidFilters_Return400(string query, string field)
    {
        var student = await StudentAsync();

        var response = await student.Http.GetAsync($"/api/stats/overview?{query}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>())!.Errors.Should().ContainKey(field);
    }
}
