namespace StudyForge.Application.Auditing;

/// <summary>Audit-log settings; bound from the <c>Audit</c> configuration section.</summary>
public sealed class AuditSettings
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "Audit";

    /// <summary>Shortest retention that can be configured, so that a typing mistake does not empty the log.</summary>
    public const int MinRetentionDays = 30;

    /// <summary>Entries older than this many days are deleted.</summary>
    public int RetentionDays { get; set; } = 365;

    /// <summary>Whether every value is in its allowed range.</summary>
    public bool IsValid() => RetentionDays >= MinRetentionDays;
}
