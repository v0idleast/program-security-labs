using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Reviews;
using StudyForge.Domain.Reviews;

namespace StudyForge.Infrastructure.Persistence.Repositories;

internal sealed class ReviewLogRepository(StudyForgeDbContext db) : EfRepository<ReviewLog>(db), IReviewLogRepository
{
    public Task<int> CountNewCardsReviewedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken) =>
        Set.CountAsync(l => l.UserId == userId && l.WasNew && l.ReviewedAt >= since, cancellationToken);
}
