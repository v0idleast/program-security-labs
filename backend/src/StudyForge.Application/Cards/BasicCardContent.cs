using StudyForge.Domain.Cards;

namespace StudyForge.Application.Cards;

/// <summary>Content of a <see cref="BasicCard"/>.</summary>
/// <param name="Question">What the student is asked (1–1000 characters).</param>
/// <param name="Answer">The expected answer (1–2000 characters).</param>
public sealed record BasicCardContent(string Question, string Answer) : CardContent
{
    /// <inheritdoc />
    public override Card CreateCard(Guid deckId, CardOrigin origin, string? explanation, DateTimeOffset now) =>
        BasicCard.Create(deckId, origin, Question, Answer, explanation, now);

    /// <inheritdoc />
    public override void ApplyTo(Card card, string? explanation, DateTimeOffset now) =>
        Expect<BasicCard>(card).Edit(Question, Answer, explanation, now);
}
