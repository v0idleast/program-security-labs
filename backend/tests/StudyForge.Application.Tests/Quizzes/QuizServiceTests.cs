using StudyForge.Application.Exceptions;
using StudyForge.Application.Quizzes;
using StudyForge.Application.Tests.Decks;
using StudyForge.Application.Tests.Reviews;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Quizzes;
using StudyForge.Domain.Reviews;
using StudyForge.Domain.Statistics;

namespace StudyForge.Application.Tests.Quizzes;

public sealed class QuizServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    private readonly FixedClock _clock = new(Start);
    private readonly TestUser _user = new(Guid.NewGuid());
    private readonly InMemoryDecks _decks = new();
    private readonly InMemoryCards _cards = new();
    private readonly InMemoryQuizzes _quizzes = new();
    private readonly InMemoryReviewStates _states;
    private readonly QuizService _service;
    private readonly Deck _deck;

    public QuizServiceTests()
    {
        _states = new InMemoryReviewStates(_cards, _decks);
        _service = new QuizService(_quizzes, _cards, _decks, _states, new QuizBuilder(new Random(1)), _user, _clock);
        _deck = Deck.Create(_user.Id, "Biology", null, null, Start);
        _decks.Add(_deck);
    }

    private BasicCard AddBasic(string question = "Q?", string answer = "cell", CardOrigin origin = CardOrigin.Manual)
    {
        var card = BasicCard.Create(_deck.Id, origin, question, answer, "because", Start);
        _cards.Add(card);
        return card;
    }

    private Task<QuizDto> Create(int count = 10, params CardKind[] kinds) =>
        _service.CreateAsync(_deck.Id, new CreateQuizRequest(count, kinds.Length == 0 ? null : kinds), default);

    private Task<QuizDto> Submit(QuizDto quiz, params QuizAnswerDto[] answers) =>
        _service.SubmitAsync(quiz.Summary.Id, new SubmitQuizRequest(answers), default);

    [Fact]
    public async Task Create_UsesOnlyAcceptedActiveCardsOfTheDeck()
    {
        AddBasic("good");
        AddBasic("draft", origin: CardOrigin.Ai);
        AddBasic("rejected", origin: CardOrigin.Ai).Reject(Start);
        AddBasic("suspended").Suspend(Start);
        _cards.Add(BasicCard.Create(Guid.NewGuid(), CardOrigin.Manual, "other deck", "A", null, Start));

        var quiz = await Create();

        quiz.Questions.Should().ContainSingle().Which.Prompt.Should().Be("good");
        quiz.Summary.Status.Should().Be(QuizStatus.InProgress);
    }

    [Fact]
    public async Task Create_FiltersKinds()
    {
        AddBasic();
        _cards.Add(ClozeCard.Create(_deck.Id, CardOrigin.Manual, "A {{c1::gap}}", null, Start));
        _cards.Add(MultipleChoiceCard.Create(_deck.Id, CardOrigin.Manual, "Pick", ["a", "b"], 0, null, Start));

        var quiz = await Create(10, CardKind.Cloze, CardKind.MultipleChoice);

        quiz.Questions.Select(q => q.Kind).Should().BeEquivalentTo([CardKind.Cloze, CardKind.MultipleChoice]);
    }

    [Fact]
    public async Task Create_WithoutSuitableCards_IsRefused()
    {
        AddBasic();

        await FluentActions.Invoking(() => Create(5, CardKind.Cloze)).Should().ThrowAsync<ConflictException>().WithMessage("*no accepted cards*");
        _quizzes.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_InArchivedDeck_IsRefused()
    {
        AddBasic();
        _deck.Archive(Start);

        await FluentActions.Invoking(() => Create()).Should().ThrowAsync<ConflictException>().WithMessage("*archived*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(51)]
    public async Task Create_ValidatesCount(int count)
    {
        AddBasic();
        (await FluentActions.Invoking(() => Create(count)).Should().ThrowAsync<DomainValidationException>()).Which.Field.Should().Be("count");
    }

    [Fact]
    public async Task Create_ValidatesKinds()
    {
        AddBasic();
        await FluentActions.Invoking(() => _service.CreateAsync(_deck.Id, new CreateQuizRequest(5, []), default)).Should().ThrowAsync<DomainValidationException>();
        await FluentActions.Invoking(() => Create(5, (CardKind)9)).Should().ThrowAsync<DomainValidationException>();
    }

    [Fact]
    public async Task Create_SecondOpenQuiz_IsRefused_UntilTheFirstEndsOrExpires()
    {
        AddBasic();
        var first = await Create();
        await FluentActions.Invoking(() => Create()).Should().ThrowAsync<ConflictException>();

        await _service.AbandonAsync(first.Summary.Id, default);
        var second = await Create();

        _clock.UtcNow = Start.AddHours(24);
        var third = await Create();
        _quizzes.Items.Single(q => q.Id == second.Summary.Id).Status.Should().Be(QuizStatus.Abandoned);
        third.Summary.Status.Should().Be(QuizStatus.InProgress);
    }

    [Fact]
    public async Task Submit_Grades_AndRevealsAnswersOnlyThen()
    {
        AddBasic();
        var quiz = await Create();
        var question = quiz.Questions[0];
        question.Result.Should().BeNull();
        await _service.SaveAnswerAsync(quiz.Summary.Id, question.Id, new SaveAnswerRequest(["cell"]), default);
        var saved = await _service.GetAsync(quiz.Summary.Id, default);
        saved.Questions[0].GivenAnswers.Should().Equal("cell");
        saved.Questions[0].Result.Should().BeNull();

        var result = await Submit(quiz);

        result.Summary.Should().BeEquivalentTo(new { Status = QuizStatus.Graded, Score = 1, Percent = 100 });
        result.Questions[0].Result.Should().BeEquivalentTo(new { IsCorrect = true, CorrectAnswers = new[] { "cell" }, Explanation = "because" });
    }

    [Fact]
    public async Task Submit_SentAnswersReplaceSavedOnes()
    {
        AddBasic();
        var quiz = await Create();
        var id = quiz.Questions[0].Id;
        await _service.SaveAnswerAsync(quiz.Summary.Id, id, new SaveAnswerRequest(["cell"]), default);

        var result = await Submit(quiz, new QuizAnswerDto(id, ["nucleus"]));

        result.Summary.Score.Should().Be(0);
        result.Questions[0].GivenAnswers.Should().Equal("nucleus");
    }

    [Fact]
    public async Task Submit_Twice_IsRefused_AndKeepsTheFirstResult()
    {
        AddBasic();
        var quiz = await Create();
        var id = quiz.Questions[0].Id;
        await Submit(quiz, new QuizAnswerDto(id, ["wrong"]));

        await FluentActions.Invoking(() => Submit(quiz, new QuizAnswerDto(id, ["cell"]))).Should().ThrowAsync<ConflictException>().WithMessage("*already*");

        (await _service.GetAsync(quiz.Summary.Id, default)).Summary.Score.Should().Be(0);
    }

    [Fact]
    public async Task Submit_RejectsRepeatedAndUnknownQuestions()
    {
        AddBasic();
        var quiz = await Create();
        var id = quiz.Questions[0].Id;

        await FluentActions.Invoking(() => Submit(quiz, new(id, ["a"]), new(id, ["b"]))).Should().ThrowAsync<DomainValidationException>();
        await FluentActions.Invoking(() => Submit(quiz, new QuizAnswerDto(Guid.NewGuid(), ["a"]))).Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task ExpiredQuiz_BecomesAbandoned_WhenLookedAt()
    {
        AddBasic();
        var quiz = await Create();
        _clock.UtcNow = Start.AddHours(24);

        await FluentActions.Invoking(() => Submit(quiz)).Should().ThrowAsync<ConflictException>().WithMessage("*24 hours*");
        (await _service.ListAsync(_deck.Id, default)).Should().ContainSingle().Which.Status.Should().Be(QuizStatus.Abandoned);
        (await _service.GetAsync(quiz.Summary.Id, default)).Questions[0].Result.Should().BeNull();
    }

    [Fact]
    public async Task OtherStudents_SeeNothing()
    {
        AddBasic();
        var quiz = await Create();
        var id = quiz.Summary.Id;
        _user.Id = Guid.NewGuid();

        var attempts = new Func<Task>[]
        {
            () => Create(),
            () => _service.ListAsync(_deck.Id, default),
            () => _service.GetAsync(id, default),
            () => _service.SaveAnswerAsync(id, quiz.Questions[0].Id, new SaveAnswerRequest(["x"]), default),
            () => Submit(quiz),
            () => _service.AbandonAsync(id, default),
        };

        foreach (var attempt in attempts)
        {
            await attempt.Should().ThrowAsync<EntityNotFoundException>();
        }
    }

    [Fact]
    public async Task Quiz_DoesNotTouchTheReviewSchedule()
    {
        var card = AddBasic();
        var state = ReviewState.StartFor(card.Id, Start);
        state.Apply(new Sm2Scheduler(), ReviewGrade.Good, Start, StudyCalendar.Utc);
        card.RecordReview(1, false, Start);
        _states.Add(state);
        var before = (state.DueAt, state.EaseFactor, state.ReviewCount, state.Version, card.Status);

        await Submit(await Create());

        (state.DueAt, state.EaseFactor, state.ReviewCount, state.Version, card.Status).Should().Be(before);
        _states.Items.Should().ContainSingle();
    }
}
