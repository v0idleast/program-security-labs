using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Quizzes;
using StudyForge.Application.Reviews;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Quizzes;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Api.IntegrationTests.Quizzes;

public sealed class QuizEndpointsTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private static async Task<QuizDto> StartAsync(StudentClient student, Guid deckId, int count = 10)
    {
        var response = await student.PostAsync($"/api/decks/{deckId}/quizzes", new CreateQuizRequest(count));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();
        return (await response.ReadAsync<QuizDto>())!;
    }

    private static Task<HttpResponseMessage> SubmitAsync(StudentClient student, QuizDto quiz, params QuizAnswerDto[] answers) =>
        student.PostAsync($"/api/quizzes/{quiz.Summary.Id}/submit", new SubmitQuizRequest(answers));

    private static async Task<(StudentClient Student, Guid DeckId, CardDto Basic)> DeckWithAllKindsAsync(WebApplicationFactory<Program> app)
    {
        var student = await StudentClient.RegisterAsync(app);
        var deck = await student.CreateDeckAsync("Mixed");
        var basic = await student.CreateCardAsync(deck.Id, new BasicCardContent("Powerhouse of the cell?", "Mitochondrion"), "ZZ-why-basic");
        await student.CreateCardAsync(deck.Id, new ClozeCardContent("{{c1::Kyiv}} is the capital of {{c2::Ukraine::country}}."), "ZZ-why-cloze");
        await student.CreateCardAsync(deck.Id, new MultipleChoiceCardContent("Largest planet?", ["Jupiter", "Mars", "Venus"], 0), "ZZ-why-choice");
        return (student, deck.Id, basic);
    }

    private static QuizAnswerDto Right(QuizQuestionDto q) => new(q.Id, q.Kind switch
    {
        CardKind.Basic => ["mitochondrian"],
        CardKind.Cloze => ["kyiv", "Ukraine"],
        _ => [q.Options.ToList().IndexOf("Jupiter").ToString(System.Globalization.CultureInfo.InvariantCulture)],
    });

    [Fact]
    public async Task FullQuiz_AllKinds_AnsweredSavedResumedAndGraded()
    {
        var (student, deckId, _) = await DeckWithAllKindsAsync(factory);
        var quiz = await StartAsync(student, deckId);
        quiz.DeckTitle.Should().Be("Mixed");
        quiz.Questions.Select(q => q.Order).Should().Equal(1, 2, 3);

        var basic = quiz.Questions.Single(q => q.Kind == CardKind.Basic);
        var save = await student.PutAsync($"/api/quizzes/{quiz.Summary.Id}/answers/{basic.Id}", new SaveAnswerRequest(["mitochondrian"]));
        save.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var resumed = (await student.GetAsync<QuizDto>($"/api/quizzes/{quiz.Summary.Id}"))!;
        resumed.Questions.Should().BeEquivalentTo(
            quiz.Questions.Select(q => q.Id == basic.Id ? q with { GivenAnswers = ["mitochondrian"] } : q),
            o => o.WithStrictOrdering(), "questions and options keep their order");

        var choice = quiz.Questions.Single(q => q.Kind == CardKind.MultipleChoice);
        var response = await SubmitAsync(student, quiz, Right(choice));
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = (await response.ReadAsync<QuizDto>())!;
        result.Summary.Should().BeEquivalentTo(new { Status = QuizStatus.Graded, Score = 2, Percent = 67, QuestionCount = 3 });
        result.Questions.Single(q => q.Kind == CardKind.Basic).Result!.IsCorrect.Should().BeTrue();
        result.Questions.Single(q => q.Kind == CardKind.MultipleChoice).Result.Should()
            .BeEquivalentTo(new { IsCorrect = true, CorrectAnswers = new[] { "Jupiter" }, Explanation = "ZZ-why-choice" });
        result.Questions.Single(q => q.Kind == CardKind.Cloze).Result.Should()
            .BeEquivalentTo(new { IsCorrect = false, CorrectAnswers = new[] { "Kyiv", "Ukraine" } });

        (await student.GetAsync<QuizDto>($"/api/quizzes/{quiz.Summary.Id}")).Should().BeEquivalentTo(result);
        (await student.GetAsync<List<QuizSummaryDto>>($"/api/decks/{deckId}/quizzes"))!.Should().ContainSingle().Which.Percent.Should().Be(67);
    }

    [Fact]
    public async Task AllRight_Gives100Percent()
    {
        var (student, deckId, _) = await DeckWithAllKindsAsync(factory);
        var quiz = await StartAsync(student, deckId);

        var result = (await (await SubmitAsync(student, quiz, [.. quiz.Questions.Select(Right)])).ReadAsync<QuizDto>())!;

        result.Summary.Should().BeEquivalentTo(new { Score = 3, Percent = 100 });
    }

    /// <summary>Looks at the raw JSON, so a property the DTO does not declare would be found as well.</summary>
    [Fact]
    public async Task RightAnswers_AreNotSentBeforeSubmission()
    {
        var (student, deckId, _) = await DeckWithAllKindsAsync(factory);
        var created = await student.PostAsync($"/api/decks/{deckId}/quizzes", new CreateQuizRequest(10));
        var quiz = (await created.ReadAsync<QuizDto>())!;
        var id = quiz.Summary.Id;
        var basic = quiz.Questions.Single(q => q.Kind == CardKind.Basic);
        var saved = await student.PutAsync($"/api/quizzes/{id}/answers/{basic.Id}", new SaveAnswerRequest(["wrong"]));

        var bodies = new List<string>
        {
            await created.Content.ReadAsStringAsync(),
            await saved.Content.ReadAsStringAsync(),
            await student.Http.GetStringAsync($"/api/quizzes/{id}"),
            await student.Http.GetStringAsync($"/api/decks/{deckId}/quizzes"),
            await (await student.PostAsync($"/api/quizzes/{id}/abandon")).Content.ReadAsStringAsync(),
            await student.Http.GetStringAsync($"/api/quizzes/{id}"),
        };

        bodies.Should().AllSatisfy(body =>
        {
            body.Should().NotContainAny("Mitochondrion", "Kyiv", "Ukraine", "ZZ-why", "{{c1");
            body.ToLowerInvariant().Should().NotContainAny("correct", "expected", "cardid");
        });
        using var json = JsonDocument.Parse(bodies[0]);
        json.RootElement.GetProperty("questions").EnumerateArray().Should()
            .OnlyContain(q => q.GetProperty("result").ValueKind == JsonValueKind.Null);
    }

    [Fact]
    public async Task SecondSubmission_Returns409_AndKeepsTheResult()
    {
        var (student, deckId, _) = await DeckWithAllKindsAsync(factory);
        var quiz = await StartAsync(student, deckId);
        (await SubmitAsync(student, quiz)).StatusCode.Should().Be(HttpStatusCode.OK);

        var second = await SubmitAsync(student, quiz, [.. quiz.Questions.Select(Right)]);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await second.ReadAsync<ProblemDetails>())!.Detail.Should().Contain("already been submitted");
        (await student.PutAsync($"/api/quizzes/{quiz.Summary.Id}/answers/{quiz.Questions[0].Id}", new SaveAnswerRequest([]))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.PostAsync($"/api/quizzes/{quiz.Summary.Id}/abandon")).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await student.GetAsync<QuizDto>($"/api/quizzes/{quiz.Summary.Id}"))!.Summary.Score.Should().Be(0);
    }

    [Fact]
    public async Task SimultaneousSubmissions_OnlyTheFirstIsSaved()
    {
        var (student, deckId, _) = await DeckWithAllKindsAsync(factory);
        var quiz = await StartAsync(student, deckId);
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();
        var repoA = first.ServiceProvider.GetRequiredService<IQuizRepository>();
        var repoB = second.ServiceProvider.GetRequiredService<IQuizRepository>();
        var a = (await repoA.FindWithQuestionsAsync(quiz.Summary.Id, default))!;
        var b = (await repoB.FindWithQuestionsAsync(quiz.Summary.Id, default))!;
        var now = DateTimeOffset.UtcNow;

        a.Submit(now);
        a.Grade(now);
        await repoA.SaveChangesAsync(default);
        b.SaveAnswer(b.Questions[0].Id, [], now);

        await FluentActions.Invoking(() => repoB.SaveChangesAsync(default)).Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task SecondOpenQuiz_IsStoppedByTheDatabaseToo()
    {
        var (student, deckId, _) = await DeckWithAllKindsAsync(factory);
        await StartAsync(student, deckId);
        (await student.PostAsync($"/api/decks/{deckId}/quizzes", new CreateQuizRequest(1))).StatusCode.Should().Be(HttpStatusCode.Conflict);

        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
        var duplicate = Quiz.Create(deckId, student.UserId, [new ClozeQuestion(Guid.NewGuid(), "{{c1::x}}", null)], DateTimeOffset.UtcNow);
        duplicate.Start(DateTimeOffset.UtcNow);
        repository.Add(duplicate);
        await FluentActions.Invoking(() => repository.SaveChangesAsync(default)).Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task EditingACard_DoesNotChangeQuizzes()
    {
        var (student, deckId, basic) = await DeckWithAllKindsAsync(factory);
        var quiz = await StartAsync(student, deckId);

        // Edited while the quiz runs: the old answer still counts.
        (await student.PutAsync($"/api/cards/{basic.Id}", new UpdateCardRequest(new BasicCardContent("New?", "New"), null))).EnsureSuccessStatusCode();
        var before = (await (await SubmitAsync(student, quiz, [.. quiz.Questions.Select(Right)])).ReadAsync<QuizDto>())!;
        before.Summary.Score.Should().Be(3);

        var after = (await student.GetAsync<QuizDto>($"/api/quizzes/{quiz.Summary.Id}"))!;
        after.Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task UnsuitableCardsAndArchivedDecks_AreRefused()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var url = $"/api/decks/{deck.Id}/quizzes";
        (await student.PostAsync(url, new CreateQuizRequest(5))).StatusCode.Should().Be(HttpStatusCode.Conflict, "the deck is empty");

        var card = await student.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));
        await student.PostAsync($"/api/cards/{card.Id}/suspend");
        (await student.PostAsync(url, new CreateQuizRequest(5))).StatusCode.Should().Be(HttpStatusCode.Conflict, "its only card is suspended");

        await student.PostAsync($"/api/cards/{card.Id}/unsuspend");
        (await student.PostAsync(url, new CreateQuizRequest(0))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await student.PostAsync(url, new CreateQuizRequest(5, []))).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        await student.PostAsync($"/api/decks/{deck.Id}/archive");
        (await student.PostAsync(url, new CreateQuizRequest(5))).StatusCode.Should().Be(HttpStatusCode.Conflict, "the deck is archived");
        (await student.GetAsync<List<QuizSummaryDto>>(url)).Should().BeEmpty();
    }

    [Fact]
    public async Task InvalidAnswer_Returns400()
    {
        var (student, deckId, _) = await DeckWithAllKindsAsync(factory);
        var quiz = await StartAsync(student, deckId);
        var choice = quiz.Questions.Single(q => q.Kind == CardKind.MultipleChoice);

        (await student.PutAsync($"/api/quizzes/{quiz.Summary.Id}/answers/{choice.Id}", new SaveAnswerRequest(["9"]))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SubmitAsync(student, quiz, new QuizAnswerDto(choice.Id, ["a", "b"]))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await student.GetAsync<QuizDto>($"/api/quizzes/{quiz.Summary.Id}"))!.Summary.Status.Should().Be(QuizStatus.InProgress, "a refused submission changes nothing");
    }

    [Fact]
    public async Task UnfinishedQuiz_IsAbandonedAfter24Hours()
    {
        var (student, deckId, _) = await DeckWithAllKindsAsync(factory);
        var quiz = await StartAsync(student, deckId);

        // The start is moved back in the database; moving the clock by a day would also expire the access token.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>();
            var row = db.Quizzes.Where(q => q.Id == quiz.Summary.Id);
            await row.ExecuteUpdateAsync(u => u.SetProperty(q => q.StartedAt, DateTimeOffset.UtcNow.AddHours(-24)));
        }

        (await SubmitAsync(student, quiz)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.GetAsync<List<QuizSummaryDto>>($"/api/decks/{deckId}/quizzes"))!.Should().ContainSingle().Which.Status.Should().Be(QuizStatus.Abandoned);
        await StartAsync(student, deckId);
    }

    [Fact]
    public async Task OtherStudents_Get404_AndAnonymous401()
    {
        var (owner, deckId, _) = await DeckWithAllKindsAsync(factory);
        var quiz = await StartAsync(owner, deckId);
        var intruder = await StudentClient.RegisterAsync(factory);
        var id = quiz.Summary.Id;

        var responses = new[]
        {
            await intruder.PostAsync($"/api/decks/{deckId}/quizzes", new CreateQuizRequest(1)),
            await intruder.Http.GetAsync($"/api/decks/{deckId}/quizzes"),
            await intruder.Http.GetAsync($"/api/quizzes/{id}"),
            await intruder.PutAsync($"/api/quizzes/{id}/answers/{quiz.Questions[0].Id}", new SaveAnswerRequest(["x"])),
            await SubmitAsync(intruder, quiz),
            await intruder.PostAsync($"/api/quizzes/{id}/abandon"),
        };

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.NotFound);
        (await owner.GetAsync<QuizDto>($"/api/quizzes/{id}"))!.Should().BeEquivalentTo(quiz, "the intruder's attempts changed nothing");
        (await factory.CreateClient().GetAsync($"/api/quizzes/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Quiz_LeavesTheReviewQueueAlone()
    {
        var (student, deckId, basic) = await DeckWithAllKindsAsync(factory);
        (await student.PostAsync("/api/reviews", new SubmitReviewRequest(basic.Id, 1, 1000))).EnsureSuccessStatusCode();
        var before = await student.Http.GetStringAsync($"/api/reviews/due?deckId={deckId}");
        var card = await student.Http.GetStringAsync($"/api/cards/{basic.Id}");

        await SubmitAsync(student, await StartAsync(student, deckId));

        (await student.Http.GetStringAsync($"/api/reviews/due?deckId={deckId}")).Should().Be(before);
        (await student.Http.GetStringAsync($"/api/cards/{basic.Id}")).Should().Be(card);
    }
}
