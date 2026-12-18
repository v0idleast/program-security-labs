using StudyForge.Domain.Reviews;

namespace StudyForge.Application.Reviews;

/// <summary>The cards to review now: due cards first (most overdue first), then new cards.</summary>
/// <param name="Scheduler">Algorithm that schedules the reviews.</param>
/// <param name="DueCount">Already-learnt cards in <paramref name="Cards"/>.</param>
/// <param name="NewCount">New cards in <paramref name="Cards"/>.</param>
/// <param name="NewCardsPerDay">Daily limit of new cards.</param>
/// <param name="NewCardsLeftToday">New cards that can still be started today (UTC day).</param>
/// <param name="Cards">The queue.</param>
public sealed record ReviewQueueDto(
    ReviewSchedulerKind Scheduler,
    int DueCount,
    int NewCount,
    int NewCardsPerDay,
    int NewCardsLeftToday,
    IReadOnlyList<DueCardDto> Cards);
