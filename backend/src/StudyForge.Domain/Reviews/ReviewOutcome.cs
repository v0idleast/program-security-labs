namespace StudyForge.Domain.Reviews;

/// <summary>What a single review changed.</summary>
/// <param name="PreviousIntervalDays">Interval before the review (0 for a new card).</param>
/// <param name="IntervalDays">Interval chosen by the scheduler.</param>
/// <param name="Lapsed">Whether the card was forgotten.</param>
public sealed record ReviewOutcome(int PreviousIntervalDays, int IntervalDays, bool Lapsed);
