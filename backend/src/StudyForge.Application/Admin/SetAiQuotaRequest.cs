using System.ComponentModel.DataAnnotations;

namespace StudyForge.Application.Admin;

/// <summary>New daily AI limit of an account.</summary>
public sealed record SetAiQuotaRequest
{
    /// <summary>Highest limit that can be set.</summary>
    public const int MaxCards = 1000;

    /// <summary>AI cards per day; 0 = rule-based cards only, <c>null</c> = the server's default. Must be present.</summary>
    [Range(0, MaxCards)]
    public required int? DailyAiQuota { get; init; }
}
