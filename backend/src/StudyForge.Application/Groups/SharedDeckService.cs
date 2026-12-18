using StudyForge.Application.Abstractions;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Application.Groups;

/// <summary>
/// What a group member can do with a deck somebody shared: look at its accepted cards and copy it. Everything else (review,
/// quiz, edit, materials) stays with the deck's owner; a member studies their own copy, so progress never mixes.
/// </summary>
public sealed class SharedDeckService(
    IGroupRepository groups,
    IDeckRepository decks,
    ICardRepository cards,
    ICurrentUser currentUser,
    IClock clock)
{
    /// <summary>Why a second copy is refused.</summary>
    public const string AlreadyCopiedMessage = "You already have a copy of this deck.";

    /// <summary>Shows a deck shared with a group of the caller.</summary>
    /// <exception cref="EntityNotFoundException">No such group of the caller, or the deck is not (or no longer) shared there.</exception>
    public async Task<SharedDeckDetailsDto> GetAsync(Guid groupId, Guid deckId, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var group = await groups.FindWithContentsAsync(groupId, cancellationToken) ?? throw new EntityNotFoundException("Group", groupId);
        group.EnsureMember(userId);
        var row = (await groups.ListSharedDecksAsync(groupId, userId, deckId, cancellationToken)).SingleOrDefault()
            ?? throw new EntityNotFoundException(nameof(Deck), deckId);
        var content = await AcceptedCardsAsync(deckId, cancellationToken);
        return new SharedDeckDetailsDto(group.Name, SharedDeckDto.From(row, userId), [.. content.Select(SharedCardDto.From)]);
    }

    /// <summary>
    /// Copies a shared deck with its accepted cards into the caller's library. The copy is independent: all cards are new,
    /// and later changes of the original do not reach it. Documents are not copied.
    /// </summary>
    /// <exception cref="EntityNotFoundException">No such deck is shared with the caller.</exception>
    /// <exception cref="ConflictException">It is the caller's own deck, already copied, or has no cards.</exception>
    public async Task<DeckDto> CopyAsync(Guid deckId, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var source = await decks.FindByIdAsync(deckId, cancellationToken);
        if (source is not null && source.IsOwnedBy(userId))
        {
            throw new ConflictException("This is already your own deck.");
        }

        if (source is null || source.IsArchived || !await groups.IsSharedWithAsync(deckId, userId, cancellationToken))
        {
            throw new EntityNotFoundException(nameof(Deck), deckId);
        }

        if (await decks.FindCopyAsync(userId, deckId, cancellationToken) is not null)
        {
            throw new ConflictException(AlreadyCopiedMessage);
        }

        var content = await AcceptedCardsAsync(deckId, cancellationToken);
        if (content.Count == 0)
        {
            throw new ConflictException("This deck has no cards to copy yet.");
        }

        var now = clock.UtcNow;
        var copy = source.CopyFor(userId, now);
        decks.Add(copy);
        for (var i = 0; i < content.Count; i++)
        {
            // New cards are studied oldest first; slightly apart they keep the order of the original.
            cards.Add(content[i].CopyTo(copy.Id, now.AddTicks(i * TimeSpan.TicksPerMicrosecond)));
        }

        await decks.SaveChangesAsync(cancellationToken);
        var counts = await cards.CountByStatusAsync([copy.Id], cancellationToken);
        return DeckDto.From(copy, counts.GetValueOrDefault(copy.Id), 0);
    }

    private async Task<List<Card>> AcceptedCardsAsync(Guid deckId, CancellationToken cancellationToken) =>
        [.. (await cards.ListByDeckAsync(deckId, null, cancellationToken)).Where(c => c.IsAccepted).OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)];
}
