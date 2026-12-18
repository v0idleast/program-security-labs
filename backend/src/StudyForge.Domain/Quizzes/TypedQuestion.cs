using StudyForge.Domain.Cards;

namespace StudyForge.Domain.Quizzes;

/// <summary>A basic card as a question: the student types the answer.</summary>
public sealed class TypedQuestion : QuizQuestion
{
    private TypedQuestion()
    {
        Expected = string.Empty;
    }

    /// <summary>Copies a basic card.</summary>
    public TypedQuestion(Guid cardId, string prompt, string expected, string? explanation)
        : base(cardId, prompt, explanation)
    {
        Expected = expected;
    }

    /// <inheritdoc />
    public override CardKind Kind => CardKind.Basic;

    /// <summary>The expected answer.</summary>
    public string Expected { get; private set; }

    /// <inheritdoc />
    public override IReadOnlyList<string?> Hints => [null];

    /// <inheritdoc />
    public override IReadOnlyList<string> CorrectAnswers => IsErased ? [] : [Expected];

    /// <inheritdoc />
    protected override int ValueCount => 1;

    /// <inheritdoc />
    protected override void EraseAnswer() => Expected = string.Empty;

    /// <inheritdoc />
    protected override bool Check(IReadOnlyList<string> given) => AnswerText.CheckerFor(Expected).IsCorrect(given[0], Expected);
}
