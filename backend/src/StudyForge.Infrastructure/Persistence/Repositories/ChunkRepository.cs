using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;

namespace StudyForge.Infrastructure.Persistence.Repositories;

internal sealed class ChunkRepository(StudyForgeDbContext db) : EfRepository<Chunk>(db), IChunkRepository
{
    public async Task<IReadOnlyList<Chunk>> ListByDocumentAsync(Guid documentId, CancellationToken cancellationToken) =>
        await Set.Where(c => c.DocumentId == documentId).OrderBy(c => c.Order).ToListAsync(cancellationToken);
}
