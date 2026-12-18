using StudyForge.Domain.Common;
using StudyForge.Domain.Statistics;

namespace StudyForge.Domain.Reviews;

/// <summary>
/// Spaced-repetition memory of one card: the scheduler's numbers and the due date. It is created at
/// the card's first review; a card without a review state is a <em>new</em> card.
/// </summary>
/// <remarks>
/// A card is <b>due</b> on its due day: when <see cref="DueAt"/> falls on or before today in the student's calendar.
/// Intervals are whole calendar days, so a card reviewed in the evening is due again any time on its due day,
/// not only after the exact hour. Every review moves the due date at least one day ahead (also on the 25-hour day when
/// the clocks go back), which makes a repeated submission of the same review detectable: the card is no longer due.
/// </remarks>
public sealed class ReviewState : AuditableEntity
{
    private ReviewState()
    {
    }

    /// <summary>The card this state belongs to (one state per card).</summary>
    public Guid CardId { get; private set; }

    /// <summary>SM-2 ease factor (≥ 1.3).</summary>
    public double EaseFactor { get; private set; }

    /// <summary>Current interval in days.</summary>
    public int IntervalDays { get; private set; }

    /// <summary>Successful reviews in a row.</summary>
    public int Repetitions { get; private set; }

    /// <summary>How often the card was forgotten (grade &lt; 3) in total.</summary>
    public int Lapses { get; private set; }

    /// <summary>Number of reviews in total.</summary>
    public int ReviewCount { get; private set; }

    /// <summary>When the card should be reviewed next (UTC).</summary>
    public DateTimeOffset DueAt { get; private set; }

    /// <summary>When the card was last reviewed (UTC); <c>null</c> before the first review.</summary>
    public DateTimeOffset? LastReviewedAt { get; private set; }

    /// <summary>
    /// Optimistic-concurrency version, incremented by every review. Two simultaneous submissions of the
    /// same review read the same version; the database accepts only the first one.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>The numbers as the schedulers see them.</summary>
    public SchedulingState Scheduling => new(EaseFactor, IntervalDays, Repetitions);

    /// <summary>Starts tracking a card that is about to be reviewed for the first time (due now).</summary>
    public static ReviewState StartFor(Guid cardId, DateTimeOffset now)
    {
        if (cardId == Guid.Empty)
        {
            throw new ArgumentException("A review state must belong to a card.", nameof(cardId));
        }

        var initial = SchedulingState.Initial;
        var state = new ReviewState
        {
            CardId = cardId,
            EaseFactor = initial.EaseFactor,
            IntervalDays = initial.IntervalDays,
            Repetitions = initial.Repetitions,
            DueAt = now.ToUniversalTime(),
        };
        state.MarkCreated(now.ToUniversalTime());
        return state;
    }

    /// <summary>Whether the card is due at <paramref name="now"/> (its due day is today or earlier).</summary>
    /// <param name="now">Current time.</param>
    /// <param name="calendar">The student's calendar.</param>
    public bool IsDue(DateTimeOffset now, StudyCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        return DueAt < calendar.EndOfDay(now);
    }

    /// <summary>
    /// Records a review: asks <paramref name="scheduler"/> for the new numbers and moves the due date
    /// to <c>now + interval</c> calendar days.
    /// </summary>
    /// <param name="scheduler">The algorithm.</param>
    /// <param name="grade">The student's grade.</param>
    /// <param name="now">Current time.</param>
    /// <param name="calendar">The student's calendar.</param>
    /// <returns>Interval before and after the review, for the review log and the card's lifecycle.</returns>
    public ReviewOutcome Apply(IReviewScheduler scheduler, ReviewGrade grade, DateTimeOffset now, StudyCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(calendar);

        var previousInterval = IntervalDays;
        var next = scheduler.Schedule(Scheduling, grade);
        var utcNow = now.ToUniversalTime();

        EaseFactor = next.EaseFactor;
        IntervalDays = Math.Clamp(next.IntervalDays, 1, SchedulingState.MaxIntervalDays);
        Repetitions = next.Repetitions;
        Lapses += grade.IsLapse ? 1 : 0;
        ReviewCount++;
        LastReviewedAt = utcNow;
        DueAt = calendar.AddDays(utcNow, IntervalDays);
        Version++;
        Touch(utcNow);

        return new ReviewOutcome(previousInterval, IntervalDays, grade.IsLapse);
    }
}
