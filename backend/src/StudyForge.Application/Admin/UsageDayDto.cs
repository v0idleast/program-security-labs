namespace StudyForge.Application.Admin;

/// <summary>Cards generated on one day.</summary>
/// <param name="Date">Day (UTC).</param>
/// <param name="AiCards">AI cards.</param>
/// <param name="RuleCards">Rule-based cards.</param>
public sealed record UsageDayDto(DateOnly Date, int AiCards, int RuleCards);
