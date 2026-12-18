using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Domain.Tests.Quizzes;

public sealed class QuizTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    private static Quiz New(int questions = 3) => Quiz.Create(
        Guid.NewGuid(),
        Guid.NewGuid(),
        [.. Enumerable.Range(0, questions).Select(i => new TypedQuestion(Guid.NewGuid(), $"Q{i}", $"answer {i}", null))],
        Now);

    private static Quiz In(QuizStatus status)
    {
        var quiz = New();
        if (status == QuizStatus.Created)
        {
            return quiz;
        }

        quiz.Start(Now);
        if (status == QuizStatus.Abandoned)
        {
            quiz.Abandon(Now);
        }

        if (status is QuizStatus.Submitted or QuizStatus.Graded)
        {
            quiz.Submit(Now);
        }

        if (status == QuizStatus.Graded)
        {
            quiz.Grade(Now);
        }

        return quiz;
    }

    private static Quiz Scored(int correct, int total)
    {
        var quiz = New(total);
        quiz.Start(Now);
        for (var i = 0; i < correct; i++)
        {
            quiz.SaveAnswer(quiz.Questions[i].Id, [$"answer {i}"], Now);
        }

        quiz.Submit(Now);
        quiz.Grade(Now);
        return quiz;
    }

    [Fact]
    public void HappyPath_GoesThroughEveryState()
    {
        var quiz = New();
        quiz.Status.Should().Be(QuizStatus.Created);
        quiz.Questions.Select(q => q.Order).Should().Equal(1, 2, 3);
        quiz.Questions.Should().OnlyContain(q => q.QuizId == quiz.Id);

        quiz.Start(Now);
        quiz.Status.Should().Be(QuizStatus.InProgress);
        quiz.ExpiresAt.Should().Be(Now.AddHours(24));

        quiz.Submit(Now.AddMinutes(5));
        quiz.Status.Should().Be(QuizStatus.Submitted);
        quiz.Score.Should().BeNull();
        quiz.Percent.Should().BeNull();

        quiz.Grade(Now.AddMinutes(5));
        quiz.Status.Should().Be(QuizStatus.Graded);
        quiz.Score.Should().Be(0);
        quiz.FinishedAt.Should().Be(Now.AddMinutes(5));
        quiz.Questions.Should().OnlyContain(q => q.IsCorrect == false);
    }

    [Theory]
    [InlineData(QuizStatus.InProgress, "Start")]
    [InlineData(QuizStatus.Submitted, "Start")]
    [InlineData(QuizStatus.Graded, "Start")]
    [InlineData(QuizStatus.Abandoned, "Start")]
    [InlineData(QuizStatus.Created, "Save")]
    [InlineData(QuizStatus.Submitted, "Save")]
    [InlineData(QuizStatus.Graded, "Save")]
    [InlineData(QuizStatus.Abandoned, "Save")]
    [InlineData(QuizStatus.Created, "Submit")]
    [InlineData(QuizStatus.Submitted, "Submit")]
    [InlineData(QuizStatus.Graded, "Submit")]
    [InlineData(QuizStatus.Abandoned, "Submit")]
    [InlineData(QuizStatus.Created, "Grade")]
    [InlineData(QuizStatus.InProgress, "Grade")]
    [InlineData(QuizStatus.Graded, "Grade")]
    [InlineData(QuizStatus.Abandoned, "Grade")]
    [InlineData(QuizStatus.Submitted, "Abandon")]
    [InlineData(QuizStatus.Graded, "Abandon")]
    [InlineData(QuizStatus.Abandoned, "Abandon")]
    public void InvalidTransitions_Throw_AndChangeNothing(QuizStatus status, string action)
    {
        var quiz = In(status);
        var version = quiz.Version;

        Action act = action switch
        {
            "Start" => () => quiz.Start(Now),
            "Save" => () => quiz.SaveAnswer(quiz.Questions[0].Id, ["answer 0"], Now),
            "Submit" => () => quiz.Submit(Now),
            "Grade" => () => quiz.Grade(Now),
            _ => () => quiz.Abandon(Now),
        };

        act.Should().Throw<InvalidStateTransitionException>();
        quiz.Status.Should().Be(status);
        quiz.Version.Should().Be(version);
        quiz.Questions[0].GivenAnswers.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, 3, 0)]
    [InlineData(1, 3, 33)]
    [InlineData(2, 3, 67)]
    [InlineData(1, 8, 13)] // 12.5 rounds up
    [InlineData(5, 8, 63)] // 62.5 rounds up, not to even
    [InlineData(3, 3, 100)]
    [InlineData(1, 1, 100)]
    public void Score_CountsCorrectAnswers(int correct, int total, int percent)
    {
        var quiz = Scored(correct, total);

        quiz.Score.Should().Be(correct);
        quiz.Percent.Should().Be(percent);
    }

    [Fact]
    public void SavedAnswer_CanBeReplaced_AndIsNotGradedBeforeSubmission()
    {
        var quiz = In(QuizStatus.InProgress);
        var question = quiz.Questions[0];

        quiz.SaveAnswer(question.Id, ["wrong"], Now);
        quiz.SaveAnswer(question.Id, ["answer 0"], Now);

        question.GivenAnswers.Should().Equal("answer 0");
        question.IsCorrect.Should().BeNull();
    }

    [Fact]
    public void Expiry_StopsAnswersAndSubmission_ButNotAbandoning()
    {
        var quiz = In(QuizStatus.InProgress);
        var end = Now.AddHours(24);

        quiz.IsExpired(end.AddTicks(-1)).Should().BeFalse();
        quiz.IsExpired(end).Should().BeTrue();
        FluentActions.Invoking(() => quiz.Submit(end)).Should().Throw<InvalidStateTransitionException>();
        FluentActions.Invoking(() => quiz.SaveAnswer(quiz.Questions[0].Id, ["x"], end)).Should().Throw<InvalidStateTransitionException>();

        quiz.Abandon(end);
        quiz.Status.Should().Be(QuizStatus.Abandoned);
        quiz.Score.Should().BeNull();
    }

    [Fact]
    public void ForeignQuestion_IsNotFound() =>
        FluentActions.Invoking(() => In(QuizStatus.InProgress).SaveAnswer(Guid.NewGuid(), ["x"], Now)).Should().Throw<EntityNotFoundException>();

    [Theory]
    [InlineData(0)]
    [InlineData(Quiz.MaxQuestions + 1)]
    public void QuestionCount_IsLimited(int count) =>
        FluentActions.Invoking(() => New(count)).Should().Throw<DomainValidationException>();

    private static Quiz WithAllKinds(Guid card, out QuizQuestion[] questions)
    {
        questions =
        [
            new TypedQuestion(card, "Secret typed?", "Secret answer", "Secret why"),
            new ClozeQuestion(card, "A {{c1::Secret gap::Secret hint}}.", "Secret why"),
            new ChoiceQuestion(card, "Secret choice?", ["Secret a", "Secret b"], 0, "Secret why", new Random(1)),
        ];
        var quiz = Quiz.Create(Guid.NewGuid(), Guid.NewGuid(), questions, Now);
        quiz.Start(Now);
        quiz.SaveAnswer(questions[0].Id, ["Secret answer"], Now);
        quiz.SaveAnswer(questions[1].Id, ["wrong"], Now);
        return quiz;
    }

    [Fact]
    public void DeletingTheCard_ErasesEveryText_AndKeepsTheVerdicts()
    {
        var card = Guid.NewGuid();
        var quiz = WithAllKinds(card, out var questions);

        quiz.EraseDeletedCards(card).Should().BeFalse("an open quiz must stay answerable");
        questions.Should().OnlyContain(q => !q.IsErased);
        quiz.Submit(Now);
        quiz.Grade(Now);
        quiz.EraseDeletedCards(Guid.NewGuid()).Should().BeFalse("another card was deleted");

        quiz.EraseDeletedCards(card).Should().BeTrue();

        quiz.Score.Should().Be(1);
        questions.Select(q => q.IsCorrect).Should().Equal(true, false, false);
        questions.Should().OnlyContain(q =>
            q.IsErased && q.Prompt == string.Empty && q.Explanation == null && q.GivenAnswers.Count == 0 && q.CorrectAnswers.Count == 0 && q.Options.Count == 0);
        questions[1].Hints.Should().BeEmpty();
        ((TypedQuestion)questions[0]).Expected.Should().BeEmpty();
        ((ClozeQuestion)questions[1]).Text.Should().BeEmpty();
        quiz.EraseDeletedCards(card).Should().BeFalse("there is nothing left to erase");
    }
}
