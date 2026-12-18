using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;

namespace StudyForge.Application.Decks;

/// <summary>A deck as returned by the API, with the number of its cards per status.</summary>
/// <param name="Id">Deck id.</param>
/// <param name="Title">Deck name.</param>
/// <param name="Subject">Course or subject, if set.</param>
/// <param name="Tags">Lower-case tags.</param>
/// <param name="IsArchived">Whether the deck is archived (read-only).</param>
/// <param name="IsCopy">Whether the deck was copied from another student's shared deck.</param>
/// <param name="SharedGroupCount">Number of groups the deck is shared with.</param>
/// <param name="CardCount">Number of cards that are not rejected.</param>
/// <param name="CardCounts">Number of cards in each status (every status is present).</param>
/// <param name="CreatedAt">Creation time (UTC).</param>
/// <param name="UpdatedAt">Last change of the deck itself (UTC).</param>
public sealed record DeckDto(
    Guid Id,
    string Title,
    string? Subject,
    IReadOnlyList<string> Tags,
    bool IsArchived,
    bool IsCopy,
    int SharedGroupCount,
    int CardCount,
    IReadOnlyDictionary<CardStatus, int> CardCounts,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <summary>Maps a deck, its per-status card counts and the number of groups it is shared with.</summary>
    public static DeckDto From(Deck deck, IReadOnlyDictionary<CardStatus, int>? counts, int sharedGroupCount)
    {
        var all = Enum.GetValues<CardStatus>().ToDictionary(s => s, s => counts?.GetValueOrDefault(s) ?? 0);
        return new DeckDto(
            deck.Id,
            deck.Title,
            deck.Subject,
            [.. deck.Tags],
            deck.IsArchived,
            deck.IsCopy,
            sharedGroupCount,
            all.Where(p => p.Key != CardStatus.Rejected).Sum(p => p.Value),
            all,
            deck.CreatedAt,
            deck.UpdatedAt);
    }
}
