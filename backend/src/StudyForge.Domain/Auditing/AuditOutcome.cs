namespace StudyForge.Domain.Auditing;

/// <summary>How an audited action ended.</summary>
public enum AuditOutcome
{
    /// <summary>It was carried out.</summary>
    Success,

    /// <summary>It was refused and changed nothing.</summary>
    Denied,
}
