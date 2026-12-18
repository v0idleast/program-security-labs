using StudyForge.Domain.Cards;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Cards;

/// <summary>A card as returned by the API.</summary>
/// <param name="Id">Card id.</param>
/// <param name="DeckId">Deck the card belongs to.</param>
/// <param name="Kind">Card kind.</param>
/// <param name="Status">Lifecycle state.</param>
/// <param name="Origin">Who produced the card.</param>
/// <param name="Provider">What generated the card; <c>null</c> for hand-written cards.</param>
/// <param name="Model">AI model that wrote the card, if any.</param>
/// <param name="IsImported">The card came from a file, so origin, provider and model are unverified.</param>
/// <param name="ChunkId">Source section of a generated card, while its document exists.</param>
/// <param name="Front">Question side as plain text.</param>
/// <param name="Back">Answer side as plain text.</param>
/// <param name="Explanation">Optional explanation.</param>
/// <param name="Content">Kind-specific content, as accepted by the edit endpoint.</param>
/// <param name="CreatedAt">Creation time (UTC).</param>
/// <param name="UpdatedAt">Last change (UTC).</param>
public sealed record CardDto(
    Guid Id,
    Guid DeckId,
    CardKind Kind,
    CardStatus Status,
    CardOrigin Origin,
    GenerationProvider? Provider,
    string? Model,
    bool IsImported,
    Guid? ChunkId,
    string Front,
    string Back,
    string? Explanation,
    CardContent Content,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <summary>Maps a card to the DTO.</summary>
    public static CardDto From(Card card) => new(
        card.Id,
        card.DeckId,
        card.Kind,
        card.Status,
        card.Origin,
        card.Provider,
        card.Model,
        card.IsImported,
        card.ChunkId,
        card.Front,
        card.Back,
        card.Explanation,
        CardContent.From(card),
        card.CreatedAt,
        card.UpdatedAt);
}
