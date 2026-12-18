using StudyForge.Domain.Generation;

namespace StudyForge.Application.Admin;

/// <summary>What one generation job used, without whose it was or what it was about.</summary>
/// <param name="CreatedAt">When it was requested (UTC).</param>
/// <param name="Status">Its state.</param>
/// <param name="Model">AI model; <c>null</c> for rule-based jobs.</param>
/// <param name="UsedFallback">Whether rules had to stand in for the AI model.</param>
/// <param name="AiCards">AI cards made.</param>
/// <param name="RuleCards">Rule-based cards made.</param>
/// <param name="InputTokens">Tokens read by the model.</param>
/// <param name="OutputTokens">Tokens written by the model.</param>
/// <param name="StartedAt">When work began.</param>
/// <param name="FinishedAt">When it ended.</param>
public sealed record GenerationUsageRow(
    DateTimeOffset CreatedAt,
    GenerationJobStatus Status,
    string? Model,
    bool UsedFallback,
    int AiCards,
    int RuleCards,
    int InputTokens,
    int OutputTokens,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);
