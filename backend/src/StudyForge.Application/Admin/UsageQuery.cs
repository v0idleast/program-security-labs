using System.ComponentModel.DataAnnotations;

namespace StudyForge.Application.Admin;

/// <summary>Period of the usage report.</summary>
public sealed record UsageQuery
{
    /// <summary>Number of days (UTC), today included.</summary>
    [Range(1, 365)]
    public int Days { get; init; } = 30;
}
