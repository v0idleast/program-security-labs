using StudyForge.Application.Abstractions;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>Persistence port for <see cref="GenerationJob"/>. Saving reports a lost race as <see cref="Exceptions.ConflictException"/>.</summary>
public interface IGenerationJobRepository : IRepository<GenerationJob>
{
    /// <summary>The waiting or running job of a student, if any.</summary>
    Task<GenerationJob?> FindActiveByUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>All waiting and running jobs, oldest first.</summary>
    Task<IReadOnlyList<GenerationJob>> ListActiveAsync(CancellationToken cancellationToken);

    /// <summary>The newest job of each document of a deck.</summary>
    Task<IReadOnlyList<GenerationJob>> ListLatestByDeckAsync(Guid deckId, CancellationToken cancellationToken);

    /// <summary>AI cards generated for a student by jobs created since <paramref name="since"/>, whatever happened to the cards later.</summary>
    Task<int> CountAiCardsSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Whether the deck still exists and is not archived, read fresh from the database.</summary>
    Task<bool> IsDeckWritableAsync(Guid deckId, CancellationToken cancellationToken);
}
