using StudyForge.Application.Abstractions;
using StudyForge.Domain.Reviews;

namespace StudyForge.Application.Reviews;

/// <summary>Persistence port for the review history (<see cref="ReviewLog"/>).</summary>
public interface IReviewLogRepository : IRepository<ReviewLog>
{
    /// <summary>How many new cards the user has reviewed for the first time since <paramref name="since"/>.</summary>
    Task<int> CountNewCardsReviewedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken);
}
