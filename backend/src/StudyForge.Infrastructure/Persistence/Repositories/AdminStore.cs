using System.Data;
using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Admin;
using StudyForge.Domain.Users;
using StudyForge.Infrastructure.Identity;

namespace StudyForge.Infrastructure.Persistence.Repositories;

/// <summary>EF Core implementation of <see cref="IAdminStore"/>.</summary>
internal sealed class AdminStore(StudyForgeDbContext db) : IAdminStore
{
    public async Task<IReadOnlyList<ManagedUser>> ListUsersAsync(CancellationToken cancellationToken) =>
        await Managed(db.Users).ToListAsync(cancellationToken);

    public Task<ManagedUser?> FindUserAsync(Guid userId, CancellationToken cancellationToken) =>
        Managed(db.Users.Where(u => u.Id == userId)).SingleOrDefaultAsync(cancellationToken);

    public async Task SetBlockedAsync(Guid userId, bool blocked, CancellationToken cancellationToken)
    {
        var user = await LoadAsync(userId, cancellationToken);
        user.IsBlocked = blocked;
        user.SecurityStamp = Guid.NewGuid().ToString();
    }

    public async Task RenewSessionStampAsync(Guid userId, CancellationToken cancellationToken) =>
        (await LoadAsync(userId, cancellationToken)).SecurityStamp = Guid.NewGuid().ToString();

    public async Task SetDailyAiQuotaAsync(Guid userId, int? dailyAiQuota, CancellationToken cancellationToken) =>
        (await LoadAsync(userId, cancellationToken)).DailyAiQuota = dailyAiQuota;

    public async Task ExclusivelyAsync(Func<Task> change, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();

        // "Serializable" makes SQLite take the write lock now (BEGIN IMMEDIATE), before the rules are checked.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            await change();
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountAiCardsAsync(
        IReadOnlyCollection<Guid> userIds, DateTimeOffset since, CancellationToken cancellationToken) =>
        await db.GenerationJobs
            .Where(j => userIds.Contains(j.UserId) && j.CreatedAt >= since)
            .GroupBy(j => j.UserId)
            .Select(g => new { g.Key, Cards = g.Sum(j => j.AiCards) })
            .ToDictionaryAsync(g => g.Key, g => g.Cards, cancellationToken);

    public async Task<IReadOnlyList<GenerationUsageRow>> ListGenerationAsync(DateTimeOffset since, CancellationToken cancellationToken) =>
        await db.GenerationJobs
            .Where(j => j.CreatedAt >= since)
            .Select(j => new GenerationUsageRow(
                j.CreatedAt, j.Status, j.Model, j.FallbackReason != null, j.AiCards, j.RuleCards, j.InputTokens, j.OutputTokens, j.StartedAt, j.FinishedAt))
            .ToListAsync(cancellationToken);

    public async Task<SystemTotalsDto> CountTotalsAsync(CancellationToken cancellationToken) => new(
        await db.Users.CountAsync(cancellationToken),
        await db.Users.CountAsync(u => u.IsBlocked, cancellationToken),
        await db.Decks.CountAsync(cancellationToken),
        await db.Cards.CountAsync(cancellationToken),
        await db.Documents.CountAsync(cancellationToken),
        await db.ReviewLogs.CountAsync(cancellationToken),
        await db.StudyGroups.CountAsync(cancellationToken));

    private async Task<ApplicationUser> LoadAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleAsync(u => u.Id == userId, cancellationToken);

        // Identity writes whole rows; a sign-in running now would otherwise put the old values back.
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        return user;
    }

    private IQueryable<ManagedUser> Managed(IQueryable<ApplicationUser> users) => users.Select(u => new ManagedUser(
        u.Id,
        u.Email!,
        u.DisplayName,
        db.UserRoles.Any(r => r.UserId == u.Id && db.Roles.Any(x => x.Id == r.RoleId && x.Name == UserRoles.Admin)) ? UserRoles.Admin : UserRoles.Student,
        u.IsBlocked,
        u.DailyAiQuota,
        u.CreatedAt,
        db.TwoFactorAuths.Any(t => t.UserId == u.Id && t.EnabledAt != null)));
}
