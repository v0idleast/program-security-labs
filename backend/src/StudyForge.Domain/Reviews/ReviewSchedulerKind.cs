namespace StudyForge.Domain.Reviews;

/// <summary>Available spaced-repetition algorithms (one <see cref="IReviewScheduler"/> each).</summary>
public enum ReviewSchedulerKind
{
    /// <summary>SuperMemo SM-2 (<see cref="Sm2Scheduler"/>), the default.</summary>
    Sm2,

    /// <summary>Leitner boxes (<see cref="LeitnerScheduler"/>).</summary>
    Leitner,
}
