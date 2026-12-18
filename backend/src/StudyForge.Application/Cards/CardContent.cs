using System.Text.Json.Serialization;
using StudyForge.Domain.Cards;

namespace StudyForge.Application.Cards;

/// <summary>
/// Kind-specific content of a card, used both in requests and responses. The JSON property
/// <c>kind</c> (<c>Basic</c>, <c>Cloze</c>, <c>MultipleChoice</c>) selects the subtype.
/// Each subtype knows how to create and how to edit its own <see cref="Card"/> subclass.
/// </summary>
/// <remarks>
/// The base type is deliberately not abstract: JSON without a <c>kind</c> deserialises to it, and its
/// methods then report a validation error for <c>kind</c> instead of failing inside the serializer.
/// </remarks>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(BasicCardContent), nameof(CardKind.Basic))]
[JsonDerivedType(typeof(ClozeCardContent), nameof(CardKind.Cloze))]
[JsonDerivedType(typeof(MultipleChoiceCardContent), nameof(CardKind.MultipleChoice))]
public record CardContent
{
    /// <summary>Creates a new card of the matching subclass.</summary>
    /// <exception cref="Domain.Exceptions.DomainValidationException">The content breaks a rule of the card kind.</exception>
    public virtual Card CreateCard(Guid deckId, CardOrigin origin, string? explanation, DateTimeOffset now) =>
        throw MissingKind();

    /// <summary>Replaces the content of an existing card.</summary>
    /// <exception cref="Domain.Exceptions.DomainValidationException">The card is of another kind, or the content breaks a rule.</exception>
    /// <exception cref="Domain.Exceptions.InvalidStateTransitionException">The card cannot be edited in its state.</exception>
    public virtual void ApplyTo(Card card, string? explanation, DateTimeOffset now) =>
        throw MissingKind();

    /// <summary>Reads the content of a card.</summary>
    public static CardContent From(Card card) => card switch
    {
        BasicCard basic => new BasicCardContent(basic.Question, basic.Answer),
        ClozeCard cloze => new ClozeCardContent(cloze.Text),
        MultipleChoiceCard choice => new MultipleChoiceCardContent(choice.Question, [.. choice.Options], choice.CorrectIndex),
        _ => throw new NotSupportedException($"Card type {card.GetType().Name} has no content mapping."),
    };

    private static Domain.Exceptions.DomainValidationException MissingKind() =>
        new("kind", "Choose the card kind: Basic, Cloze or MultipleChoice.");

    /// <summary>Casts <paramref name="card"/> to the subclass this content edits.</summary>
    /// <exception cref="Domain.Exceptions.DomainValidationException">The card is of another kind.</exception>
    protected static TCard Expect<TCard>(Card card)
        where TCard : Card =>
        card as TCard ?? throw new Domain.Exceptions.DomainValidationException("kind", "The kind of an existing card cannot be changed.");
}
