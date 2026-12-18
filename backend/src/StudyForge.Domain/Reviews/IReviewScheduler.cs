namespace StudyForge.Domain.Reviews;

/// <summary>
/// Strategy that decides when a card is shown again. Implementations: <see cref="Sm2Scheduler"/>
/// and <see cref="LeitnerScheduler"/>; the review service only depends on this interface, so the
/// algorithm can be switched in configuration without changing any other code.
/// </summary>
public interface IReviewScheduler
{
    /// <summary>Which algorithm this is (stored on every review log entry).</summary>
    ReviewSchedulerKind Kind { get; }

    /// <summary>Computes the state after a review with <paramref name="grade"/>.</summary>
    /// <param name="current">State before the review.</param>
    /// <param name="grade">How well the student recalled the card.</param>
    /// <returns>The new state; <see cref="SchedulingState.IntervalDays"/> is always ≥ 1.</returns>
    SchedulingState Schedule(SchedulingState current, ReviewGrade grade);
}
