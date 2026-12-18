using StudyForge.Domain.Cards;

namespace StudyForge.Domain.Quizzes;

/// <summary>A cloze card as a question: the student fills in every gap, and all of them must be right.</summary>
public sealed class ClozeQuestion : QuizQuestion
{
    private ClozeQuestion()
    {
        Text = string.Empty;
    }

    /// <summary>Copies a cloze card.</summary>
    public ClozeQuestion(Guid cardId, string text, string? explanation)
        : base(cardId, ClozeText.Parse(text).RenderPrompt(), explanation)
    {
        Text = text;
    }

    /// <inheritdoc />
    public override CardKind Kind => CardKind.Cloze;

    /// <summary>Cloze source text, which includes the answers.</summary>
    public string Text { get; private set; }

    /// <inheritdoc />
    public override IReadOnlyList<string?> Hints => [.. Gaps.Select(g => g.Hint)];

    /// <inheritdoc />
    public override IReadOnlyList<string> CorrectAnswers => [.. Gaps.Select(g => g.Answer)];

    /// <inheritdoc />
    protected override int ValueCount => Gaps.Count;

    private IReadOnlyList<ClozeGap> Gaps => IsErased ? [] : ClozeText.Parse(Text).Gaps;

    /// <inheritdoc />
    protected override void EraseAnswer() => Text = string.Empty;

    /// <inheritdoc />
    protected override bool Check(IReadOnlyList<string> given) =>
        CorrectAnswers.Zip(given).All(pair => AnswerText.CheckerFor(pair.First).IsCorrect(pair.Second, pair.First));
}
