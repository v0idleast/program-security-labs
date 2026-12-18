using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Generation;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Infrastructure.Identity;

/// <summary>Reads what an account may generate.</summary>
internal sealed class AiQuotaStore(StudyForgeDbContext db) : IAiQuotaStore
{
    public Task<int?> GetDailyLimitAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.Where(u => u.Id == userId).Select(u => u.DailyAiQuota).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> IsBlockedAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Id == userId && u.IsBlocked, cancellationToken);
}
