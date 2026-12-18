using StudyForge.Application.Abstractions;
using StudyForge.Domain.Auditing;

namespace StudyForge.Application.Auditing;

/// <summary>Filters of the audit log; those left out match everything.</summary>
public sealed record AuditQuery : PageQuery
{
    /// <summary>Only this action.</summary>
    public AuditAction? Action { get; init; }

    /// <summary>Only this outcome.</summary>
    public AuditOutcome? Outcome { get; init; }

    /// <summary>Only entries done by, or to, this account.</summary>
    public Guid? UserId { get; init; }

    /// <summary>First day (UTC).</summary>
    public DateOnly? From { get; init; }

    /// <summary>Last day (UTC), included.</summary>
    public DateOnly? To { get; init; }
}
