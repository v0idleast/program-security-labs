using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Generation;
using StudyForge.Domain.Generation;

namespace StudyForge.Infrastructure.Persistence.Repositories;

internal sealed class GenerationJobRepository(StudyForgeDbContext db) : EfRepository<GenerationJob>(db), IGenerationJobRepository
{
    private const int SqliteConstraint = 19;

    public Task<GenerationJob?> FindActiveByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        Set.FirstOrDefaultAsync(
            j => j.UserId == userId && (j.Status == GenerationJobStatus.Queued || j.Status == GenerationJobStatus.Running), cancellationToken);

    public async Task<IReadOnlyList<GenerationJob>> ListActiveAsync(CancellationToken cancellationToken) =>
        await Set
            .Where(j => j.Status == GenerationJobStatus.Queued || j.Status == GenerationJobStatus.Running)
            .OrderBy(j => j.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<GenerationJob>> ListLatestByDeckAsync(Guid deckId, CancellationToken cancellationToken)
    {
        var all = await (
                from job in Set
                join document in Db.Documents on job.DocumentId equals document.Id
                where document.DeckId == deckId
                orderby job.CreatedAt descending
                select job)
            .ToListAsync(cancellationToken);
        return [.. all.DistinctBy(j => j.DocumentId)];
    }

    public Task<int> CountAiCardsSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken) =>
        Set.Where(j => j.UserId == userId && j.CreatedAt >= since).SumAsync(j => j.AiCards, cancellationToken);

    public Task<bool> IsDeckWritableAsync(Guid deckId, CancellationToken cancellationToken) =>
        Db.Decks.AnyAsync(d => d.Id == deckId && !d.IsArchived, cancellationToken);

    public override async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is SqliteException { SqliteErrorCode: SqliteConstraint })
        {
            // The job changed meanwhile (cancel and worker met), a second job was started at the same moment, or the material was deleted.
            var isNew = ex.Entries.Any(e => e.Entity is GenerationJob && e.State == EntityState.Added);
            Db.ChangeTracker.Clear();
            throw new ConflictException(isNew ? GenerationService.AlreadyActiveMessage : "This generation was changed at the same moment. Try again.");
        }
    }
}
