using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Documents;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Documents;

namespace StudyForge.Infrastructure.Persistence.Repositories;

internal sealed class DocumentRepository(StudyForgeDbContext db) : EfRepository<Document>(db), IDocumentRepository
{
    /// <summary>SQLite result code of a violated constraint (here: a chunk whose document was deleted meanwhile).</summary>
    private const int SqliteConstraint = 19;

    public async Task<IReadOnlyList<Document>> ListByDeckAsync(Guid deckId, CancellationToken cancellationToken) =>
        await Set.Where(d => d.DeckId == deckId).ToListAsync(cancellationToken);

    public Task<long> SumSizeAsync(Guid ownerId, CancellationToken cancellationToken) =>
        Set.Where(d => Db.Decks.Any(k => k.Id == d.DeckId && k.OwnerId == ownerId)).SumAsync(d => (long)d.SizeBytes, cancellationToken);

    public async Task<IReadOnlyList<Document>> ListByStatusAsync(DocumentStatus status, CancellationToken cancellationToken) =>
        await Set.Where(d => d.Status == status).ToListAsync(cancellationToken);

    public override async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is SqliteException { SqliteErrorCode: SqliteConstraint })
        {
            // The document row disappeared between loading and saving (its deck or the document itself was deleted).
            Db.ChangeTracker.Clear();
            throw new ConflictException("This material was deleted while it was being changed.");
        }
    }
}
