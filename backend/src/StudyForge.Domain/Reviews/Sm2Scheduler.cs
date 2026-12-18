namespace StudyForge.Domain.Reviews;

/// <summary>
/// The SuperMemo-2 algorithm (P. Woźniak, 1987), as used by Anki and most flashcard apps.
/// </summary>
/// <remarks>
/// For grade <c>q</c> (0–5) and the card's ease factor <c>EF</c>, repetitions <c>n</c>, interval <c>I</c>:
/// <code>
/// if q &lt; 3:   n = 0;  I = 1                          // lapse: start the card again tomorrow
/// else:        n = n + 1
///              I = 1            when n = 1
///                  6            when n = 2
///                  round(I · EF) when n ≥ 3            // EF from before this review
/// EF = max(1.3, EF + 0.1 − (5 − q) · (0.08 + (5 − q) · 0.02))
/// </code>
/// EF changes by +0.10 (q=5), 0.00 (q=4), −0.14 (q=3), −0.32 (q=2), −0.54 (q=1), −0.80 (q=0).
/// Example with Good (q=4) every time, EF stays 2.5: intervals 1, 6, 15, 38, 95 days.
/// Implementation details: <c>round</c> rounds halves up (37.5 → 38, not banker's rounding) and EF is
/// rounded to two decimals so floating-point noise never accumulates.
/// </remarks>
public sealed class Sm2Scheduler : IReviewScheduler
{
    /// <summary>Interval after the first successful review.</summary>
    public const int FirstIntervalDays = 1;

    /// <summary>Interval after the second successful review in a row.</summary>
    public const int SecondIntervalDays = 6;

    /// <inheritdoc />
    public ReviewSchedulerKind Kind => ReviewSchedulerKind.Sm2;

    /// <inheritdoc />
    public SchedulingState Schedule(SchedulingState current, ReviewGrade grade)
    {
        ArgumentNullException.ThrowIfNull(current);

        int repetitions;
        int interval;
        if (grade.IsLapse)
        {
            repetitions = 0;
            interval = FirstIntervalDays;
        }
        else
        {
            repetitions = current.Repetitions + 1;
            interval = repetitions switch
            {
                1 => FirstIntervalDays,
                2 => SecondIntervalDays,
                _ => GrowInterval(current.IntervalDays, current.EaseFactor),
            };
        }

        return new SchedulingState(NextEaseFactor(current.EaseFactor, grade), interval, repetitions);
    }

    /// <summary>The SM-2 ease-factor update: <c>EF + 0.1 − (5 − q)(0.08 + (5 − q)·0.02)</c>, at least 1.3.</summary>
    public static double NextEaseFactor(double easeFactor, ReviewGrade grade)
    {
        var distance = ReviewGrade.Max - grade.Value; // 0 for a perfect answer … 5 for a blackout
        var next = easeFactor + 0.1 - (distance * (0.08 + (distance * 0.02)));
        return Math.Round(Math.Max(SchedulingState.MinEaseFactor, next), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary><c>round(I · EF)</c>, kept between 1 day and <see cref="SchedulingState.MaxIntervalDays"/>.</summary>
    private static int GrowInterval(int intervalDays, double easeFactor)
    {
        var grown = Math.Round(Math.Max(1, intervalDays) * easeFactor, MidpointRounding.AwayFromZero);
        return (int)Math.Clamp(grown, 1, SchedulingState.MaxIntervalDays);
    }
}
