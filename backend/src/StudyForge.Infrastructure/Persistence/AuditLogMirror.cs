using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using StudyForge.Domain.Auditing;

namespace StudyForge.Infrastructure.Persistence;

/// <summary>
/// Writes every saved audit entry to the server log too. The log has the address and the request id, and it survives the loss of the database.
/// </summary>
internal sealed class AuditLogMirror(ILogger<AuditLogMirror> logger) : SaveChangesInterceptor
{
    private List<AuditEntry> _entries = [];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        _entries = [.. eventData.Context!.ChangeTracker.Entries<AuditEntry>().Where(e => e.State == EntityState.Added).Select(e => e.Entity)];
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        foreach (var entry in _entries)
        {
            logger.Log(
                entry.Outcome == AuditOutcome.Denied ? LogLevel.Warning : LogLevel.Information,
                new EventId(3001, "audit"),
                "{Action} {Outcome} on {TargetType} {TargetId} by {ActorId}: {Details}",
                entry.Action,
                entry.Outcome,
                entry.TargetType,
                entry.TargetId,
                entry.ActorId?.ToString() ?? "-",
                entry.Details ?? "-");
        }

        _entries = [];
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }
}
