using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Domain.Auditing;

namespace StudyForge.Infrastructure.Persistence.Repositories;

/// <summary>EF Core implementation of <see cref="IAuditLog"/>.</summary>
internal sealed class AuditLog(StudyForgeDbContext db) : IAuditLog
{
    public void Add(AuditEntry entry) => db.AuditEntries.Add(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public Task<bool> HasDeniedSinceAsync(
        Guid? actorId, AuditAction action, Guid targetId, string reason, DateTimeOffset since, CancellationToken cancellationToken) =>
        db.AuditEntries.AnyAsync(
            e => e.Timestamp > since && e.Outcome == AuditOutcome.Denied && e.Action == action && e.Details == reason
                 && e.ActorId == actorId && (actorId != null || e.TargetId == targetId),
            cancellationToken);

    public async Task<PagedResult<AuditEntryDto>> SearchAsync(AuditQuery query, CancellationToken cancellationToken)
    {
        DateTimeOffset? from = query.From is { } first ? new DateTimeOffset(first, TimeOnly.MinValue, TimeSpan.Zero) : null;
        DateTimeOffset? to = query.To is { } last ? new DateTimeOffset(last, TimeOnly.MaxValue, TimeSpan.Zero) : null;
        var matches = db.AuditEntries.AsNoTracking().Where(e =>
            (query.Action == null || e.Action == query.Action)
            && (query.Outcome == null || e.Outcome == query.Outcome)
            && (query.UserId == null || e.ActorId == query.UserId || (e.TargetType == AuditTarget.User && e.TargetId == query.UserId))
            && (from == null || e.Timestamp >= from)
            && (to == null || e.Timestamp <= to));

        var total = await matches.CountAsync(cancellationToken);
        var page = await matches
            .OrderByDescending(e => e.Timestamp)
            .ThenBy(e => e.Id)
            .Skip(query.CountBefore())
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var ids = page.SelectMany(e => new[] { e.ActorId, e.TargetType == AuditTarget.User ? e.TargetId : null }).OfType<Guid>().Distinct().ToList();
        var users = await db.Users
            .Where(u => ids.Contains(u.Id))
            .Select(u => new AuditUserDto(u.Id, u.DisplayName, u.Email))
            .ToDictionaryAsync(u => u.Id, cancellationToken);
        AuditUserDto User(Guid id) => users.GetValueOrDefault(id) ?? new AuditUserDto(id, null, null);

        return new PagedResult<AuditEntryDto>(
            [.. page.Select(e => new AuditEntryDto(
                e.Id,
                e.Timestamp,
                e.ActorId is { } actor ? User(actor) : null,
                e.Action,
                e.Outcome,
                e.TargetType,
                e.TargetId,
                e.TargetType == AuditTarget.User ? User(e.TargetId) : null,
                e.Details))],
            total,
            query.Page,
            query.PageSize);
    }
}
