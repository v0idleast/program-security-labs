using StudyForge.Application.Cards;
using StudyForge.Domain.Cards;

namespace StudyForge.Application.Groups;

/// <summary>
/// A card of a shared deck. Unlike <see cref="CardDto"/> it has no learning state, no link to the lecture text and no
/// dates: those belong to the deck's owner.
/// </summary>
/// <param name="Id">Card id.</param>
/// <param name="Kind">Card kind.</param>
/// <param name="Origin">Who wrote the card.</param>
/// <param name="Model">AI model that wrote it, if any.</param>
/// <param name="IsImported">The card came from a file, so origin and model are unverified.</param>
/// <param name="Front">Question side as plain text.</param>
/// <param name="Back">Answer side as plain text.</param>
/// <param name="Explanation">Optional explanation.</param>
/// <param name="Content">Kind-specific content.</param>
public sealed record SharedCardDto(
    Guid Id, CardKind Kind, CardOrigin Origin, string? Model, bool IsImported, string Front, string Back, string? Explanation, CardContent Content)
{
    /// <summary>Maps a card to the DTO.</summary>
    public static SharedCardDto From(Card card) =>
        new(card.Id, card.Kind, card.Origin, card.Model, card.IsImported, card.Front, card.Back, card.Explanation, CardContent.From(card));
}
