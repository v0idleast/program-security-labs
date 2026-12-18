using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Cards;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Reviews;
using StudyForge.Application.Statistics;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Reviews;
using StudyForge.Domain.Statistics;

namespace StudyForge.Api.IntegrationTests.Reviews;

public sealed class ReviewEndpointsTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private static Task<HttpResponseMessage> Review(StudentClient client, Guid cardId, int grade) =>
        client.PostAsync("/api/reviews", new SubmitReviewRequest(cardId, grade, 2000));

    [Fact]
    public async Task FullSession_NewCardIsLearnt_ThenComesBackOnItsDueDay()
    {
        var clock = new MutableClock();
        using var app = factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IClock>(clock)));
        var student = await StudentClient.RegisterAsync(app);
        var deck = await student.CreateDeckAsync("Physics");
        var card = await student.CreateCardAsync(deck.Id, new BasicCardContent("Unit of force?", "Newton"));

        var queue = (await student.GetAsync<ReviewQueueDto>("/api/reviews/due"))!;
        queue.Scheduler.Should().Be(ReviewSchedulerKind.Sm2);
        queue.NewCount.Should().Be(1);
        var queued = queue.Cards.Should().ContainSingle().Subject;
        queued.Should().BeEquivalentTo(new { CardId = card.Id, DeckTitle = "Physics", IsNew = true, Front = "Unit of force?", Back = "Newton" });
        queued.Grades.Select(g => g.Grade).Should().Equal(1, 3, 4, 5);

        var first = await Review(student, card.Id, 4);
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = (await first.ReadAsync<ReviewResultDto>())!;
        result.Should().BeEquivalentTo(new { IntervalDays = 1, Repetitions = 1, EaseFactor = 2.5, Status = CardStatus.Learning });
        result.DueAt.Offset.Should().Be(TimeSpan.Zero);

        (await student.GetAsync<ReviewQueueDto>("/api/reviews/due"))!.Cards.Should().BeEmpty();
        (await student.GetAsync<CardDto>($"/api/cards/{card.Id}"))!.Status.Should().Be(CardStatus.Learning);

        clock.Advance(TimeSpan.FromDays(1));
        var next = (await student.GetAsync<ReviewQueueDto>("/api/reviews/due"))!;
        next.DueCount.Should().Be(1);
        next.Cards.Single().Grades.Single(g => g.Grade == 4).IntervalDays.Should().Be(6);

        var second = (await (await Review(student, card.Id, 4)).ReadAsync<ReviewResultDto>())!;
        second.IntervalDays.Should().Be(6);
        second.PreviousIntervalDays.Should().Be(1);
    }

    [Fact]
    public async Task DuplicateSubmission_Returns409_AndIsNotCounted()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var card = await student.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));

        (await Review(student, card.Id, 5)).StatusCode.Should().Be(HttpStatusCode.OK);
        var duplicate = await Review(student, card.Id, 5);

        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await duplicate.ReadAsync<ProblemDetails>())!.Detail.Should().Contain("not due");
        using var scope = factory.Services.CreateScope();
        var state = await scope.ServiceProvider.GetRequiredService<IReviewStateRepository>().FindByCardIdAsync(card.Id, default);
        state!.ReviewCount.Should().Be(1);
    }

    [Fact]
    public async Task SimultaneousSubmissions_OnlyTheFirstIsSaved()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var card = await student.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));
        (await Review(student, card.Id, 4)).EnsureSuccessStatusCode();

        // Two requests load the same version of the state (both see the card as due) …
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();
        var repoA = first.ServiceProvider.GetRequiredService<IReviewStateRepository>();
        var repoB = second.ServiceProvider.GetRequiredService<IReviewStateRepository>();
        var stateA = (await repoA.FindByCardIdAsync(card.Id, default))!;
        var stateB = (await repoB.FindByCardIdAsync(card.Id, default))!;
        var later = stateA.DueAt.AddHours(1);

        // … the first save wins, the second is rejected by the concurrency version.
        stateA.Apply(new Sm2Scheduler(), ReviewGrade.Good, later, StudyCalendar.Utc);
        await repoA.SaveChangesAsync(default);
        stateB.Apply(new Sm2Scheduler(), ReviewGrade.Good, later, StudyCalendar.Utc);
        await FluentActions.Invoking(() => repoB.SaveChangesAsync(default)).Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task NonReviewableCards_AreExcluded_AndCannotBeReviewed()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var suspended = await student.CreateCardAsync(deck.Id, new BasicCardContent("Suspended", "A"));
        (await student.PostAsync($"/api/cards/{suspended.Id}/suspend")).EnsureSuccessStatusCode();
        var archivedDeck = await student.CreateDeckAsync("Archived");
        var archived = await student.CreateCardAsync(archivedDeck.Id, new BasicCardContent("Archived", "A"));
        (await student.PostAsync($"/api/decks/{archivedDeck.Id}/archive")).EnsureSuccessStatusCode();

        (await student.GetAsync<ReviewQueueDto>("/api/reviews/due"))!.Cards.Should().BeEmpty();
        (await student.GetAsync<ReviewQueueDto>($"/api/reviews/due?deckId={archivedDeck.Id}"))!.Cards.Should().BeEmpty();
        (await Review(student, suspended.Id, 4)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Review(student, archived.Id, 4)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task InvalidGrade_Returns400WithGradeField()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var card = await student.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));

        var response = await Review(student, card.Id, 7);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>())!.Errors.Should().ContainKey("grade");
    }

    [Fact]
    public async Task OtherStudentsCards_CannotBeQueuedOrReviewed()
    {
        var owner = await StudentClient.RegisterAsync(factory);
        var intruder = await StudentClient.RegisterAsync(factory);
        var deck = await owner.CreateDeckAsync();
        var card = await owner.CreateCardAsync(deck.Id, new BasicCardContent("Private", "A"));

        (await intruder.GetAsync<ReviewQueueDto>("/api/reviews/due"))!.Cards.Should().BeEmpty();
        (await intruder.Http.GetAsync($"/api/reviews/due?deckId={deck.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Review(intruder, card.Id, 5)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var ownQueue = (await owner.GetAsync<ReviewQueueDto>("/api/reviews/due"))!;
        ownQueue.Cards.Should().ContainSingle().Which.IsNew.Should().BeTrue("the intruder's attempt changed nothing");
    }

    [Fact]
    public async Task Anonymous_IsRejected()
    {
        var anonymous = factory.CreateClient();

        (await anonymous.GetAsync("/api/reviews/due")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>One student in Kyiv (UTC+2) who studies shortly before and after local midnight; in UTC both moments are on the same day.</summary>
    [Fact]
    public async Task TodayIsTheStudentsDay_InTheQueueTheLimitAndTheStatistics()
    {
        const string Kyiv = "timeZone=Europe/Kyiv";
        var clock = new MutableClock();
        using var app = factory.WithWebHostBuilder(b => b
            .UseSetting("Review:NewCardsPerDay", "2")
            .ConfigureServices(s => s.AddSingleton<IClock>(clock)));
        var student = await StudentClient.RegisterAsync(app);
        var deck = await student.CreateDeckAsync();
        var cards = new List<CardDto>();
        for (var i = 0; i < 4; i++)
        {
            cards.Add(await student.CreateCardAsync(deck.Id, new BasicCardContent($"q{i}", "a")));
        }

        Task<HttpResponseMessage> ReviewInKyivAsync(int card) =>
            student.PostAsync("/api/reviews", new { cardId = cards[card].Id, grade = 4, elapsedMs = 1, timeZone = "Europe/Kyiv" });
        async Task<ReviewQueueDto> QueueAsync() => (await student.GetAsync<ReviewQueueDto>($"/api/reviews/due?{Kyiv}"))!;
        async Task<StatsOverviewDto> StatsAsync() => (await student.GetAsync<StatsOverviewDto>($"/api/stats/overview?{Kyiv}"))!;

        clock.Set(new DateTimeOffset(2026, 12, 14, 23, 50, 0, TimeSpan.FromHours(2)).ToUniversalTime());
        (await ReviewInKyivAsync(0)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReviewInKyivAsync(1)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReviewInKyivAsync(2)).StatusCode.Should().Be(HttpStatusCode.Conflict, "two new cards a day");
        (await QueueAsync()).Cards.Should().BeEmpty();

        clock.Set(new DateTimeOffset(2026, 12, 15, 0, 10, 0, TimeSpan.FromHours(2)).ToUniversalTime());
        var queue = await QueueAsync();
        queue.Should().BeEquivalentTo(new { DueCount = 2, NewCount = 2, NewCardsLeftToday = 2 });
        var stats = await StatsAsync();
        stats.Due.Should().BeEquivalentTo(new { Today = 4, Reviews = 2, NewCards = 2 }, "the dashboard announces what the queue contains");
        stats.Streak.Should().BeEquivalentTo(new { Current = 1, StudiedToday = false });

        (await ReviewInKyivAsync(0)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReviewInKyivAsync(0)).StatusCode.Should().Be(HttpStatusCode.Conflict, "a double click does not count twice");
        (await StatsAsync()).Streak.Should().BeEquivalentTo(new { Current = 2, StudiedToday = true });
    }

    [Fact]
    public async Task AnUnknownTimeZone_IsRefused()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var card = await student.CreateCardAsync(deck.Id, new BasicCardContent("q", "a"));

        (await student.Http.GetAsync("/api/reviews/due?timeZone=Mars/Base")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await student.PostAsync("/api/reviews", new { cardId = card.Id, grade = 4, elapsedMs = 1, timeZone = "Mars/Base" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
