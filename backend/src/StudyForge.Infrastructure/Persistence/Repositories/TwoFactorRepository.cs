using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Auth;
using StudyForge.Domain.Users;

namespace StudyForge.Infrastructure.Persistence.Repositories;

internal sealed class TwoFactorRepository(StudyForgeDbContext db) : ITwoFactorRepository
{
    public Task<TwoFactorAuth?> FindAsync(Guid userId, CancellationToken cancellationToken) =>
        db.TwoFactorAuths.SingleOrDefaultAsync(t => t.UserId == userId, cancellationToken);

    public void Add(TwoFactorAuth twoFactor) => db.TwoFactorAuths.Add(twoFactor);

    public void Remove(TwoFactorAuth twoFactor) => db.TwoFactorAuths.Remove(twoFactor);
}
