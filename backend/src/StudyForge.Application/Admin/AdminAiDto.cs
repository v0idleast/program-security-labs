using StudyForge.Application.Generation;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Admin;

/// <summary>State of the AI provider. Provider and models come from the server's configuration and cannot be changed here.</summary>
/// <param name="Provider">Configured provider.</param>
/// <param name="IsPaid">Whether that provider costs money (never by default).</param>
/// <param name="IsAvailable">Whether it can be used right now.</param>
/// <param name="Reason">Why not.</param>
/// <param name="Models">Approved models and whether they are installed.</param>
/// <param name="DefaultDailyQuota">AI cards per account and day, unless an account has its own limit.</param>
/// <param name="MaxCardsPerJob">Most cards per generation.</param>
/// <param name="RequestTimeoutSeconds">Time limit of one request to a local model.</param>
/// <param name="ActiveJobs">Jobs waiting or running.</param>
public sealed record AdminAiDto(
    GenerationProvider Provider,
    bool IsPaid,
    bool IsAvailable,
    string? Reason,
    IReadOnlyList<AiModelInfo> Models,
    int DefaultDailyQuota,
    int MaxCardsPerJob,
    int RequestTimeoutSeconds,
    int ActiveJobs);
