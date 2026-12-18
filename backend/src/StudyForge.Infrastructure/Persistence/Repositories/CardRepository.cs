using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Cards;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Cards;

namespace StudyForge.Infrastructure.Persistence.Repositories;

internal sealed class CardRepository(StudyForgeDbContext db) : EfRepository<Card>(db), ICardRepository
{
    private const int SqliteConstraint = 19;

    public async Task<IReadOnlyList<Card>> ListByDeckAsync(Guid deckId, CardStatus? status, CancellationToken cancellationToken) =>
        await Set.Where(c => c.DeckId == deckId && (status == null || c.Status == status)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Card>> ListByIdsInDeckAsync(
        Guid deckId, IReadOnlyCollection<Guid> cardIds, CancellationToken cancellationToken) =>
        await Set.Where(c => c.DeckId == deckId && cardIds.Contains(c.Id)).ToListAsync(cancellationToken);

    public Task<bool> AnyFromDocumentAsync(Guid documentId, CancellationToken cancellationToken) =>
        Set.AnyAsync(c => Db.Chunks.Any(k => k.Id == c.ChunkId && k.DocumentId == documentId), cancellationToken);

    public override async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is SqliteException { SqliteErrorCode: SqliteConstraint })
        {
            // The card or its deck was deleted between loading and saving.
            Db.ChangeTracker.Clear();
            throw new ConflictException("The card or its deck has just been deleted.");
        }
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyDictionary<CardStatus, int>>> CountByStatusAsync(
        IReadOnlyCollection<Guid> deckIds, CancellationToken cancellationToken)
    {
        if (deckIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyDictionary<CardStatus, int>>();
        }

        var rows = await Set
            .Where(c => deckIds.Contains(c.DeckId))
            .GroupBy(c => new { c.DeckId, c.Status })
            .Select(g => new { g.Key.DeckId, g.Key.Status, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(r => r.DeckId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyDictionary<CardStatus, int>)g.ToDictionary(r => r.Status, r => r.Count));
    }
}
