using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Domain.Auditing;

namespace StudyForge.Application.Tests.Auditing;

internal sealed class InMemoryAuditLog : IAuditLog
{
    public List<AuditEntry> Entries { get; } = [];

    public void Add(AuditEntry entry) => Entries.Add(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<bool> HasDeniedSinceAsync(
        Guid? actorId, AuditAction action, Guid targetId, string reason, DateTimeOffset since, CancellationToken cancellationToken) =>
        Task.FromResult(Entries.Exists(e => e.Timestamp > since && e.Outcome == AuditOutcome.Denied && e.Action == action && e.Details == reason
            && e.ActorId == actorId && (actorId is not null || e.TargetId == targetId)));

    public Task<PagedResult<AuditEntryDto>> SearchAsync(AuditQuery query, CancellationToken cancellationToken) => throw new NotSupportedException();
}
