using StudyForge.Domain.Cards;

namespace StudyForge.Application.Cards;

/// <summary>Content of a <see cref="MultipleChoiceCard"/>.</summary>
/// <param name="Question">What the student is asked.</param>
/// <param name="Options">2–6 distinct options.</param>
/// <param name="CorrectIndex">Zero-based index of the correct option.</param>
public sealed record MultipleChoiceCardContent(string Question, IReadOnlyList<string> Options, int CorrectIndex) : CardContent
{
    /// <inheritdoc />
    public override Card CreateCard(Guid deckId, CardOrigin origin, string? explanation, DateTimeOffset now) =>
        MultipleChoiceCard.Create(deckId, origin, Question, Options ?? [], CorrectIndex, explanation, now);

    /// <inheritdoc />
    public override void ApplyTo(Card card, string? explanation, DateTimeOffset now) =>
        Expect<MultipleChoiceCard>(card).Edit(Question, Options ?? [], CorrectIndex, explanation, now);
}
