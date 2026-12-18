namespace StudyForge.Application.Admin;

/// <summary>Generation use of all accounts together in the last days, and the size of the system.</summary>
/// <param name="Totals">What the system holds now.</param>
/// <param name="Jobs">Generation jobs requested.</param>
/// <param name="FailedJobs">Jobs that made no cards.</param>
/// <param name="FallbackJobs">Jobs in which rules had to stand in for the AI model.</param>
/// <param name="AiCards">AI cards made.</param>
/// <param name="RuleCards">Rule-based cards made.</param>
/// <param name="Seconds">Time spent on finished jobs.</param>
/// <param name="InputTokens">Tokens read by the model.</param>
/// <param name="OutputTokens">Tokens written by the model.</param>
/// <param name="Daily">Cards per day, oldest first, with empty days.</param>
/// <param name="Models">Use per model, most cards first.</param>
public sealed record UsageDto(
    SystemTotalsDto Totals,
    int Jobs,
    int FailedJobs,
    int FallbackJobs,
    int AiCards,
    int RuleCards,
    long Seconds,
    long InputTokens,
    long OutputTokens,
    IReadOnlyList<UsageDayDto> Daily,
    IReadOnlyList<ModelUsageDto> Models);
