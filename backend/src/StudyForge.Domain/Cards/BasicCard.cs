using StudyForge.Domain.Common;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Domain.Cards;

/// <summary>Classic flashcard: a question and its free-text answer.</summary>
public sealed class BasicCard : Card
{
    /// <summary>Maximum length of <see cref="Question"/>.</summary>
    public const int QuestionMaxLength = 1000;

    /// <summary>Maximum length of <see cref="Answer"/>.</summary>
    public const int AnswerMaxLength = 2000;

    private BasicCard()
    {
        Question = string.Empty;
        Answer = string.Empty;
    }

    private BasicCard(Guid deckId, CardOrigin origin, string question, string answer, string? explanation, DateTimeOffset now)
        : base(deckId, origin, explanation, now)
    {
        Question = Guard.RequiredText(question, "question", QuestionMaxLength);
        Answer = Guard.RequiredText(answer, "answer", AnswerMaxLength);
    }

    /// <inheritdoc />
    public override CardKind Kind => CardKind.Basic;

    /// <summary>What the student is asked.</summary>
    public string Question { get; private set; }

    /// <summary>The expected answer.</summary>
    public string Answer { get; private set; }

    /// <inheritdoc />
    public override string Front => Question;

    /// <inheritdoc />
    public override string Back => Answer;

    /// <inheritdoc />
    public override QuizQuestion CreateQuizQuestion(Random random) => new TypedQuestion(Id, Question, Answer, Explanation);

    /// <summary>Creates a basic card.</summary>
    /// <exception cref="Exceptions.DomainValidationException">A field is empty or too long.</exception>
    public static BasicCard Create(Guid deckId, CardOrigin origin, string question, string answer, string? explanation, DateTimeOffset now) =>
        new(deckId, origin, question, answer, explanation, now);

    /// <summary>Replaces the content; the lifecycle state is kept.</summary>
    /// <exception cref="Exceptions.InvalidStateTransitionException">The card is rejected.</exception>
    /// <exception cref="Exceptions.DomainValidationException">A field is empty or too long.</exception>
    public void Edit(string question, string answer, string? explanation, DateTimeOffset now)
    {
        EnsureEditable(nameof(Edit));
        var newQuestion = Guard.RequiredText(question, "question", QuestionMaxLength);
        var newAnswer = Guard.RequiredText(answer, "answer", AnswerMaxLength);
        SetExplanation(explanation);
        Question = newQuestion;
        Answer = newAnswer;
        MarkEdited(now);
    }

    /// <inheritdoc />
    protected override Card CopyContent(Guid deckId, DateTimeOffset now) => Create(deckId, Origin, Question, Answer, Explanation, now);
}
