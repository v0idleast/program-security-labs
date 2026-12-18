using StudyForge.Domain.Cards;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>A generation job as returned by the API; polled for progress.</summary>
/// <param name="Id">Job id.</param>
/// <param name="DocumentId">Source document; <c>null</c> once deleted.</param>
/// <param name="Status">State.</param>
/// <param name="RequestedCount">Cards asked for.</param>
/// <param name="Kinds">Kinds asked for.</param>
/// <param name="RequestedGenerator">AI or rules.</param>
/// <param name="Provider">Provider chosen at the start.</param>
/// <param name="Model">Model chosen at the start.</param>
/// <param name="AiCards">Drafts written by AI so far.</param>
/// <param name="RuleCards">Drafts written by rules so far.</param>
/// <param name="DiscardedCards">Invalid or duplicate cards dropped so far.</param>
/// <param name="FallbackReason">Why rules replaced the AI.</param>
/// <param name="ErrorMessage">Why the job failed.</param>
/// <param name="JobsAhead">Other jobs that run first.</param>
/// <param name="EstimatedSecondsLeft">Rough remaining time of an active AI job.</param>
/// <param name="CreatedAt">When it was requested (UTC).</param>
/// <param name="StartedAt">When it started (UTC).</param>
/// <param name="FinishedAt">When it ended (UTC).</param>
public sealed record GenerationJobDto(
    Guid Id,
    Guid? DocumentId,
    GenerationJobStatus Status,
    int RequestedCount,
    IReadOnlyList<CardKind> Kinds,
    RequestedGenerator RequestedGenerator,
    GenerationProvider Provider,
    string? Model,
    int AiCards,
    int RuleCards,
    int DiscardedCards,
    string? FallbackReason,
    string? ErrorMessage,
    int JobsAhead,
    int? EstimatedSecondsLeft,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);
