using StudyForge.Application.Abstractions;
using StudyForge.Domain.Auditing;

namespace StudyForge.Application.Auditing;

/// <summary>Storage of the audit log. Entries can be added and read, never changed; only the retention limit removes them.</summary>
public interface IAuditLog
{
    /// <summary>Adds an entry; it is stored together with the next saved change, so both happen or neither does.</summary>
    void Add(AuditEntry entry);

    /// <summary>Stores entries that accompany no other change.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Whether a refused action like this was noted since a moment: by the same actor whatever the target, or, for actions without a known
    /// actor, with the same target.
    /// </summary>
    Task<bool> HasDeniedSinceAsync(Guid? actorId, AuditAction action, Guid targetId, string reason, DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Returns the entries a query asks for, newest first.</summary>
    Task<PagedResult<AuditEntryDto>> SearchAsync(AuditQuery query, CancellationToken cancellationToken);
}
