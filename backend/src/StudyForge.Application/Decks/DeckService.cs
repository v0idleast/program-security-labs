using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Application.Cards;
using StudyForge.Application.Documents;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Application.Decks;

/// <summary>
/// Deck use cases for the signed-in student. Every operation is limited to the caller's own decks:
/// a deck of another user is reported as not found, so its existence is not revealed. This also holds for decks shared
/// in a study group, which are read through <see cref="Groups.SharedDeckService"/> only.
/// </summary>
public sealed class DeckService(
    IDeckRepository decks,
    ICardRepository cards,
    IDocumentRepository documents,
    IFileStorage storage,
    AuditTrail audit,
    ICurrentUser currentUser,
    IClock clock)
{
    /// <summary>Returns the caller's active or archived decks, most recently changed first.</summary>
    public async Task<IReadOnlyList<DeckDto>> ListAsync(bool archived, CancellationToken cancellationToken)
    {
        var owned = await decks.ListByOwnerAsync(currentUser.UserId, archived, cancellationToken);
        var ids = owned.Select(d => d.Id).ToList();
        var counts = await cards.CountByStatusAsync(ids, cancellationToken);
        var shares = await decks.CountSharesAsync(ids, cancellationToken);
        return [.. owned
            .OrderByDescending(d => d.UpdatedAt)
            .Select(d => DeckDto.From(d, counts.GetValueOrDefault(d.Id), shares.GetValueOrDefault(d.Id)))];
    }

    /// <summary>Returns one of the caller's decks.</summary>
    /// <exception cref="EntityNotFoundException">No such deck, or it belongs to someone else.</exception>
    public async Task<DeckDto> GetAsync(Guid deckId, CancellationToken cancellationToken)
    {
        var deck = await GetOwnedAsync(deckId, cancellationToken);
        return await ToDtoAsync(deck, cancellationToken);
    }

    /// <summary>Creates a deck owned by the caller.</summary>
    /// <exception cref="DomainValidationException">A value breaks a deck rule.</exception>
    public async Task<DeckDto> CreateAsync(SaveDeckRequest request, CancellationToken cancellationToken)
    {
        var deck = Deck.Create(currentUser.UserId, request.Title, request.Subject, request.Tags, clock.UtcNow);
        decks.Add(deck);
        await decks.SaveChangesAsync(cancellationToken);
        return DeckDto.From(deck, null, 0);
    }

    /// <summary>Changes title, subject and tags.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is archived.</exception>
    public async Task<DeckDto> UpdateAsync(Guid deckId, SaveDeckRequest request, CancellationToken cancellationToken)
    {
        var deck = await GetOwnedAsync(deckId, cancellationToken);
        deck.UpdateDetails(request.Title, request.Subject, request.Tags, clock.UtcNow);
        await decks.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(deck, cancellationToken);
    }

    /// <summary>Archives a deck.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is already archived.</exception>
    public Task<DeckDto> ArchiveAsync(Guid deckId, CancellationToken cancellationToken) =>
        ChangeAsync(deckId, deck => deck.Archive(clock.UtcNow), cancellationToken);

    /// <summary>Restores an archived deck.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is not archived.</exception>
    public Task<DeckDto> UnarchiveAsync(Guid deckId, CancellationToken cancellationToken) =>
        ChangeAsync(deckId, deck => deck.Unarchive(clock.UtcNow), cancellationToken);

    /// <summary>
    /// Deletes a deck together with its cards, its study materials, their stored files and every text of its quizzes. What the student did
    /// stays in the statistics without any content: reviews, and date and score of finished quizzes.
    /// </summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    public async Task DeleteAsync(Guid deckId, CancellationToken cancellationToken)
    {
        var deck = await GetOwnedAsync(deckId, cancellationToken);
        var storedFiles = (await documents.ListByDeckAsync(deck.Id, cancellationToken)).Select(d => d.StorageKey).ToList();
        audit.Record(currentUser.UserId, AuditAction.DeleteDeck, AuditTarget.Deck, deck.Id);
        await decks.DeleteAsync(deck, cancellationToken);

        // Database rows (cards, documents, chunks) go by cascade; the files are removed after the commit.
        foreach (var key in storedFiles)
        {
            await storage.DeleteAsync(key, CancellationToken.None);
        }
    }

    /// <summary>
    /// Loads a deck of the caller. Shared with <see cref="CardService"/> so both use the same ownership rule.
    /// </summary>
    /// <exception cref="EntityNotFoundException">No such deck, or it belongs to someone else.</exception>
    internal static async Task<Deck> GetOwnedAsync(IDeckRepository decks, Guid ownerId, Guid deckId, CancellationToken cancellationToken)
    {
        var deck = await decks.FindByIdAsync(deckId, cancellationToken);
        return deck is not null && deck.IsOwnedBy(ownerId)
            ? deck
            : throw new EntityNotFoundException(nameof(Deck), deckId);
    }

    private Task<Deck> GetOwnedAsync(Guid deckId, CancellationToken cancellationToken) =>
        GetOwnedAsync(decks, currentUser.UserId, deckId, cancellationToken);

    private async Task<DeckDto> ChangeAsync(Guid deckId, Action<Deck> change, CancellationToken cancellationToken)
    {
        var deck = await GetOwnedAsync(deckId, cancellationToken);
        change(deck);
        await decks.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(deck, cancellationToken);
    }

    private async Task<DeckDto> ToDtoAsync(Deck deck, CancellationToken cancellationToken)
    {
        var counts = await cards.CountByStatusAsync([deck.Id], cancellationToken);
        var shares = await decks.CountSharesAsync([deck.Id], cancellationToken);
        return DeckDto.From(deck, counts.GetValueOrDefault(deck.Id), shares.GetValueOrDefault(deck.Id));
    }
}
