using StudyForge.Domain.Cards;

namespace StudyForge.Application.Cards;

/// <summary>Content of a <see cref="ClozeCard"/>.</summary>
/// <param name="Text">Text with gaps such as <c>{{c1::answer}}</c> or <c>{{c1::answer::hint}}</c>.</param>
public sealed record ClozeCardContent(string Text) : CardContent
{
    /// <inheritdoc />
    public override Card CreateCard(Guid deckId, CardOrigin origin, string? explanation, DateTimeOffset now) =>
        ClozeCard.Create(deckId, origin, Text, explanation, now);

    /// <inheritdoc />
    public override void ApplyTo(Card card, string? explanation, DateTimeOffset now) =>
        Expect<ClozeCard>(card).Edit(Text, explanation, now);
}
