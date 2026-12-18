using StudyForge.Application.Abstractions;
using StudyForge.Domain.Documents;

namespace StudyForge.Application.Documents;

/// <summary>Persistence port for <see cref="Document"/>.</summary>
public interface IDocumentRepository : IRepository<Document>
{
    /// <summary>Returns all documents of a deck (any status).</summary>
    Task<IReadOnlyList<Document>> ListByDeckAsync(Guid deckId, CancellationToken cancellationToken);

    /// <summary>Total size of the files a student has uploaded, in bytes.</summary>
    Task<long> SumSizeAsync(Guid ownerId, CancellationToken cancellationToken);

    /// <summary>Returns every document in <paramref name="status"/>, across all users (used by the background worker).</summary>
    Task<IReadOnlyList<Document>> ListByStatusAsync(DocumentStatus status, CancellationToken cancellationToken);
}
