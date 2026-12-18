using StudyForge.Domain.Common;

namespace StudyForge.Domain.Auditing;

/// <summary>
/// One line of the audit log: who did what to which object, when and with what result. Nothing on it can change; it is deleted only when
/// it is older than the configured retention.
/// </summary>
/// <remarks>
/// It holds ids, never titles, file names or card texts: administrators read the log but have no access to learning content.
/// </remarks>
public sealed class AuditEntry : Entity
{
    /// <summary>Longest <see cref="Details"/>.</summary>
    public const int DetailsMaxLength = 300;

    private AuditEntry()
    {
    }

    /// <summary>User who acted; <c>null</c> for the server itself.</summary>
    public Guid? ActorId { get; private set; }

    /// <summary>What was done.</summary>
    public AuditAction Action { get; private set; }

    /// <summary>How it ended.</summary>
    public AuditOutcome Outcome { get; private set; }

    /// <summary>Kind of object it was done to.</summary>
    public AuditTarget TargetType { get; private set; }

    /// <summary>Id of that object, which may no longer exist.</summary>
    public Guid TargetId { get; private set; }

    /// <summary>Short explanation written by the application, e.g. the old and new limit.</summary>
    public string? Details { get; private set; }

    /// <summary>When it happened (UTC).</summary>
    public DateTimeOffset Timestamp { get; private set; }

    /// <summary>Creates an entry.</summary>
    /// <exception cref="ArgumentException">There is no target.</exception>
    public static AuditEntry Create(
        Guid? actorId, AuditAction action, AuditOutcome outcome, AuditTarget targetType, Guid targetId, string? details, DateTimeOffset now)
    {
        if (targetId == Guid.Empty)
        {
            throw new ArgumentException("An audit entry needs a target.", nameof(targetId));
        }

        var text = details?.Trim();
        return new AuditEntry
        {
            ActorId = actorId,
            Action = action,
            Outcome = outcome,
            TargetType = targetType,
            TargetId = targetId,
            Details = string.IsNullOrEmpty(text) ? null : text.Length <= DetailsMaxLength ? text : text[..(DetailsMaxLength - 1)] + "…",
            Timestamp = now,
        };
    }
}
