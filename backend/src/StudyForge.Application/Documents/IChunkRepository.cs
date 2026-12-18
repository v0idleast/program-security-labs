using StudyForge.Application.Abstractions;
using StudyForge.Domain.Documents;

namespace StudyForge.Application.Documents;

/// <summary>Persistence port for <see cref="Chunk"/>.</summary>
public interface IChunkRepository : IRepository<Chunk>
{
    /// <summary>Returns the chunks of a document in document order.</summary>
    Task<IReadOnlyList<Chunk>> ListByDocumentAsync(Guid documentId, CancellationToken cancellationToken);
}
