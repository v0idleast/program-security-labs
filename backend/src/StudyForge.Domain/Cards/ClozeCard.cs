using StudyForge.Domain.Common;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Domain.Cards;

/// <summary>Fill-the-gap card: a sentence with deletions such as <c>{{c1::Paris}}</c>.</summary>
public sealed class ClozeCard : Card
{
    /// <summary>Maximum length of <see cref="Text"/>.</summary>
    public const int TextMaxLength = 2000;

    private ClozeCard()
    {
        Text = string.Empty;
    }

    private ClozeCard(Guid deckId, CardOrigin origin, string text, string? explanation, DateTimeOffset now)
        : base(deckId, origin, explanation, now)
    {
        Text = ValidText(text);
    }

    /// <inheritdoc />
    public override CardKind Kind => CardKind.Cloze;

    /// <summary>Cloze source text with gap markup.</summary>
    public string Text { get; private set; }

    /// <summary>The parsed gaps.</summary>
    public IReadOnlyList<ClozeGap> Gaps => ClozeText.Parse(Text).Gaps;

    /// <inheritdoc />
    public override string Front => ClozeText.Parse(Text).RenderPrompt();

    /// <inheritdoc />
    public override string Back => ClozeText.Parse(Text).RenderAnswer();

    /// <inheritdoc />
    public override QuizQuestion CreateQuizQuestion(Random random) => new ClozeQuestion(Id, Text, Explanation);

    /// <summary>Creates a cloze card.</summary>
    /// <exception cref="Exceptions.DomainValidationException">The text is empty, too long or malformed.</exception>
    public static ClozeCard Create(Guid deckId, CardOrigin origin, string text, string? explanation, DateTimeOffset now) =>
        new(deckId, origin, text, explanation, now);

    /// <summary>Replaces the text; the lifecycle state is kept.</summary>
    /// <exception cref="Exceptions.InvalidStateTransitionException">The card is rejected.</exception>
    /// <exception cref="Exceptions.DomainValidationException">The text is empty, too long or malformed.</exception>
    public void Edit(string text, string? explanation, DateTimeOffset now)
    {
        EnsureEditable(nameof(Edit));
        var newText = ValidText(text);
        SetExplanation(explanation);
        Text = newText;
        MarkEdited(now);
    }

    /// <inheritdoc />
    protected override Card CopyContent(Guid deckId, DateTimeOffset now) => Create(deckId, Origin, Text, Explanation, now);

    private static string ValidText(string text)
    {
        var value = Guard.RequiredText(text, "text", TextMaxLength);
        ClozeText.Parse(value);
        return value;
    }
}
