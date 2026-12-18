namespace StudyForge.Domain.Reviews;

/// <summary>
/// The Leitner box system (S. Leitner, 1972): cards move between five boxes; each box has a fixed
/// review interval. A remembered card moves one box up, a forgotten card goes back to box 1.
/// </summary>
/// <remarks>
/// <code>
/// box      1   2   3   4    5
/// interval 1d  3d  7d  14d  30d
/// box = min(repetitions + 1, 5)      // a new card (0 repetitions) is in box 1
/// </code>
/// The box is derived from <see cref="SchedulingState.Repetitions"/> (successful reviews in a row),
/// which both schedulers maintain the same way, so switching the algorithm keeps the card's history.
/// The ease factor is not used and stays unchanged.
/// </remarks>
public sealed class LeitnerScheduler : IReviewScheduler
{
    /// <summary>Review interval of boxes 1–5 in days.</summary>
    public static IReadOnlyList<int> BoxIntervalsDays { get; } = [1, 3, 7, 14, 30];

    /// <summary>Number of boxes.</summary>
    public static int BoxCount => BoxIntervalsDays.Count;

    /// <inheritdoc />
    public ReviewSchedulerKind Kind => ReviewSchedulerKind.Leitner;

    /// <summary>Box (1–5) of a card with <paramref name="repetitions"/> successful reviews in a row.</summary>
    public static int BoxFor(int repetitions) => Math.Clamp(repetitions + 1, 1, BoxCount);

    /// <inheritdoc />
    public SchedulingState Schedule(SchedulingState current, ReviewGrade grade)
    {
        ArgumentNullException.ThrowIfNull(current);

        var repetitions = grade.IsLapse ? 0 : current.Repetitions + 1;
        var box = BoxFor(repetitions);
        return current with { IntervalDays = BoxIntervalsDays[box - 1], Repetitions = repetitions };
    }
}
