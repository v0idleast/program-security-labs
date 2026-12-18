using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>What the student needs to know before generating cards.</summary>
/// <param name="Provider">Configured provider.</param>
/// <param name="IsAvailable">Whether AI can be used right now.</param>
/// <param name="Reason">Why not.</param>
/// <param name="Models">Approved models.</param>
/// <param name="Quota">Daily limit.</param>
/// <param name="MaxCardsPerJob">Most cards in one generation.</param>
/// <param name="ActiveJobId">The student's waiting or running job, if any; only one is allowed.</param>
public sealed record AiStatusDto(
    GenerationProvider Provider,
    bool IsAvailable,
    string? Reason,
    IReadOnlyList<AiModelInfo> Models,
    AiQuotaDto Quota,
    int MaxCardsPerJob,
    Guid? ActiveJobId);
