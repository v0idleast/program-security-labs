namespace StudyForge.Application.Groups;

/// <summary>A deck shared with a group.</summary>
/// <param name="DeckId">The shared deck.</param>
/// <param name="Title">Deck name.</param>
/// <param name="Subject">Course or subject, if set.</param>
/// <param name="Tags">Tags.</param>
/// <param name="OwnerName">Name of the member who shared it.</param>
/// <param name="IsMine">Whether the caller owns the deck.</param>
/// <param name="IsHidden">The deck is archived, so only its owner sees it here.</param>
/// <param name="CardCount">Accepted cards.</param>
/// <param name="SharedAt">When it was shared (UTC).</param>
/// <param name="MyCopyId">The caller's own copy of the deck, if there is one.</param>
public sealed record SharedDeckDto(
    Guid DeckId,
    string Title,
    string? Subject,
    IReadOnlyList<string> Tags,
    string OwnerName,
    bool IsMine,
    bool IsHidden,
    int CardCount,
    DateTimeOffset SharedAt,
    Guid? MyCopyId)
{
    /// <summary>Maps a row for the member who looks at it.</summary>
    public static SharedDeckDto From(SharedDeckRow row, Guid viewerId) => new(
        row.Deck.Id,
        row.Deck.Title,
        row.Deck.Subject,
        [.. row.Deck.Tags],
        row.OwnerName,
        row.Deck.IsOwnedBy(viewerId),
        row.Deck.IsArchived,
        row.CardCount,
        row.SharedAt,
        row.CopyId);
}
