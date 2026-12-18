using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Cards;
using StudyForge.Application.Quizzes;
using StudyForge.Application.Statistics;
using StudyForge.Domain.Quizzes;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Api.IntegrationTests.Reliability;

/// <summary>Deleting cards and decks removes their content everywhere, while numbers of past studying stay.</summary>
public sealed class HistoryRetentionTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private const string Secret = "ZZsecret";

    private static async Task<(StudentClient Student, Guid DeckId, List<CardDto> Cards)> DeckAsync(WebApplicationFactory<Program> app)
    {
        var student = await StudentClient.RegisterAsync(app);
        var deck = await student.CreateDeckAsync($"{Secret} title");
        return (student, deck.Id, [
            await student.CreateCardAsync(deck.Id, new BasicCardContent($"{Secret} question?", $"{Secret} answer"), $"{Secret} why"),
            await student.CreateCardAsync(deck.Id, new ClozeCardContent($"A {{{{c1::{Secret} gap}}}} sentence.")),
            await student.CreateCardAsync(deck.Id, new MultipleChoiceCardContent($"{Secret} choice?", [$"{Secret} a", "b"], 0)),
        ]);
    }

    private static async Task<QuizDto> StartAsync(StudentClient student, Guid deckId) =>
        (await (await student.PostAsync($"/api/decks/{deckId}/quizzes", new CreateQuizRequest(10))).ReadAsync<QuizDto>())!;

    /// <summary>Answers everything right.</summary>
    private static async Task<QuizDto> SubmitAsync(StudentClient student, QuizDto quiz)
    {
        var answers = quiz.Questions.Select(q => new QuizAnswerDto(q.Id, q.Kind switch
        {
            Domain.Cards.CardKind.Basic => [$"{Secret} answer"],
            Domain.Cards.CardKind.Cloze => [$"{Secret} gap"],
            _ => [q.Options.ToList().IndexOf($"{Secret} a").ToString(System.Globalization.CultureInfo.InvariantCulture)],
        }));
        var response = await student.PostAsync($"/api/quizzes/{quiz.Summary.Id}/submit", new SubmitQuizRequest([.. answers]));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.ReadAsync<QuizDto>())!;
    }

    private static Task<StatsOverviewDto?> StatsAsync(StudentClient student) => student.GetAsync<StatsOverviewDto>("/api/stats/overview");

    private static async Task<List<QuizQuestion>> StoredQuestionsAsync(WebApplicationFactory<Program> app, Guid quizId)
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>().QuizQuestions.Where(q => q.QuizId == quizId).ToListAsync();
    }

    [Fact]
    public async Task DeletingADeck_KeepsReviewsAndQuizResults_WithoutAnyContent()
    {
        var (student, deckId, cards) = await DeckAsync(factory);
        foreach (var card in cards)
        {
            (await student.PostAsync("/api/reviews", new { cardId = card.Id, grade = 4, elapsedMs = 1000 })).EnsureSuccessStatusCode();
        }

        var graded = await SubmitAsync(student, await StartAsync(student, deckId));
        graded.Summary.Percent.Should().Be(100);
        var open = await StartAsync(student, deckId);
        var before = (await StatsAsync(student))!;

        (await student.Http.DeleteAsync($"/api/decks/{deckId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var after = (await StatsAsync(student))!;
        after.Reviews.Should().BeEquivalentTo(before.Reviews);
        after.Streak.Should().Be(before.Streak);
        after.Quizzes.Should().Be(before.Quizzes);
        var attempt = after.QuizAttempts.Should().ContainSingle().Subject;
        attempt.Should().BeEquivalentTo(new { graded.Summary.Id, DeckId = (Guid?)null, DeckTitle = (string?)null, Score = 3, QuestionCount = 3 });
        after.Decks.Should().BeEmpty();

        var result = (await student.GetAsync<QuizDto>($"/api/quizzes/{graded.Summary.Id}"))!;
        result.DeckId.Should().BeNull();
        result.Questions.Should().BeEmpty();
        result.Summary.Should().BeEquivalentTo(graded.Summary);
        (await student.Http.GetAsync($"/api/quizzes/{open.Summary.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound, "an unfinished quiz has no result to keep");
        (await StoredQuestionsAsync(factory, graded.Summary.Id)).Should().BeEmpty();

        foreach (var url in new[] { "/api/stats/overview", "/api/stats/heatmap", "/api/stats/weak-topics", $"/api/quizzes/{graded.Summary.Id}" })
        {
            (await student.Http.GetStringAsync(url)).Should().NotContain(Secret, url);
        }
    }

    [Fact]
    public async Task DeletingCards_ErasesTheirTextFromFinishedQuizzes_ButKeepsVerdicts()
    {
        var (student, deckId, cards) = await DeckAsync(factory);
        var graded = await SubmitAsync(student, await StartAsync(student, deckId));
        var abandoned = await StartAsync(student, deckId);
        (await student.PostAsync($"/api/quizzes/{abandoned.Summary.Id}/abandon")).EnsureSuccessStatusCode();

        foreach (var card in cards)
        {
            (await student.Http.DeleteAsync($"/api/cards/{card.Id}")).EnsureSuccessStatusCode();
        }

        foreach (var id in new[] { graded.Summary.Id, abandoned.Summary.Id })
        {
            (await StoredQuestionsAsync(factory, id)).Should().HaveCount(3).And.OnlyContain(q => q.IsErased, "erased in the database, not only hidden");
        }

        var after = (await student.GetAsync<QuizDto>($"/api/quizzes/{graded.Summary.Id}"))!;
        after.Summary.Should().BeEquivalentTo(graded.Summary);
        after.Questions.Should().HaveCount(3).And.OnlyContain(q => q.Prompt == string.Empty && q.Options.Count == 0 && q.GivenAnswers.Count == 0);
        after.Questions.Select(q => q.Result!).Should().OnlyContain(r => r.IsCorrect && r.CorrectAnswers.Count == 0 && r.Explanation == null && r.CardId == null);
        (await StatsAsync(student))!.Quizzes.AccuracyPercent.Should().Be(100);
    }

    [Fact]
    public async Task ACardDeletedDuringAQuiz_CanStillBeAnswered_AndIsErasedAfterwards()
    {
        var (student, deckId, cards) = await DeckAsync(factory);
        var quiz = await StartAsync(student, deckId);

        (await student.Http.DeleteAsync($"/api/cards/{cards[0].Id}")).EnsureSuccessStatusCode();

        var running = (await student.GetAsync<QuizDto>($"/api/quizzes/{quiz.Summary.Id}"))!;
        running.Questions.Should().OnlyContain(q => q.Prompt.Length > 0);
        var graded = await SubmitAsync(student, running);
        graded.Summary.Score.Should().Be(3);
        graded.Questions.Where(q => q.Prompt.Length == 0).Should().ContainSingle().Which.Result!.IsCorrect.Should().BeTrue();
        (await StoredQuestionsAsync(factory, quiz.Summary.Id)).Count(q => q.IsErased).Should().Be(1);
    }

    [Fact]
    public async Task AnExpiredQuiz_IsAbandoned_ErasedAndDoesNotBlockTheNextOne()
    {
        var clock = new MutableClock();
        await using var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IClock>(clock)));
        var (student, deckId, cards) = await DeckAsync(app);
        var old = await StartAsync(student, deckId);
        (await student.Http.DeleteAsync($"/api/cards/{cards[0].Id}")).EnsureSuccessStatusCode();

        clock.Advance(TimeSpan.FromHours(25));
        var history = (await student.GetAsync<List<QuizSummaryDto>>($"/api/decks/{deckId}/quizzes"))!;

        history.Should().ContainSingle().Which.Status.Should().Be(QuizStatus.Abandoned);
        (await StoredQuestionsAsync(app, old.Summary.Id)).Count(q => q.IsErased).Should().Be(1);
        (await StatsAsync(student))!.Quizzes.Completed.Should().Be(0, "an abandoned quiz has no result");
        (await StartAsync(student, deckId)).Questions.Should().HaveCount(2);
    }
}
