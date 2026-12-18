using StudyForge.Domain.Common;

namespace StudyForge.Domain.Reviews;

/// <summary>
/// One answered card in a review session (append-only history). Used for statistics (retention,
/// streak, heatmap) and for the daily new-card limit.
/// </summary>
public sealed class ReviewLog : Entity
{
    /// <summary>Longest answer time that is stored; longer pauses are capped (the student left the screen).</summary>
    public const int MaxElapsedMs = 10 * 60 * 1000;

    private ReviewLog()
    {
    }

    /// <summary>Reviewed card; cleared when it is deleted, because the student still studied that day.</summary>
    public Guid? CardId { get; private set; }

    /// <summary>Deck of the card; cleared when it is deleted.</summary>
    public Guid? DeckId { get; private set; }

    /// <summary>Student who reviewed it.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Grade 0–5.</summary>
    public int Grade { get; private set; }

    /// <summary>When the review happened (UTC).</summary>
    public DateTimeOffset ReviewedAt { get; private set; }

    /// <summary>Time from showing the card to grading it, in milliseconds.</summary>
    public int ElapsedMs { get; private set; }

    /// <summary>Interval before the review (0 for a new card).</summary>
    public int PreviousIntervalDays { get; private set; }

    /// <summary>Interval chosen by the scheduler.</summary>
    public int NewIntervalDays { get; private set; }

    /// <summary>Ease factor after the review.</summary>
    public double EaseFactor { get; private set; }

    /// <summary>Whether this was the card's first review (counts towards the daily new-card limit).</summary>
    public bool WasNew { get; private set; }

    /// <summary>Algorithm that scheduled this review.</summary>
    public ReviewSchedulerKind Scheduler { get; private set; }

    /// <summary>Creates the log entry for a review that has just been applied to <paramref name="state"/>.</summary>
    /// <param name="state">The card's review state after the review.</param>
    /// <param name="deckId">Deck of the card.</param>
    /// <param name="userId">Student who reviewed.</param>
    /// <param name="grade">Grade given.</param>
    /// <param name="outcome">Result of <see cref="ReviewState.Apply"/>.</param>
    /// <param name="scheduler">Algorithm used.</param>
    /// <param name="elapsedMs">Answer time in ms; negative values become 0, long pauses are capped.</param>
    /// <param name="now">Review time.</param>
    public static ReviewLog Record(
        ReviewState state,
        Guid deckId,
        Guid userId,
        ReviewGrade grade,
        ReviewOutcome outcome,
        ReviewSchedulerKind scheduler,
        int elapsedMs,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(outcome);
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("A review must have a reviewer.", nameof(userId));
        }

        return new ReviewLog
        {
            CardId = state.CardId,
            DeckId = deckId,
            UserId = userId,
            Grade = grade.Value,
            ReviewedAt = now.ToUniversalTime(),
            ElapsedMs = Math.Clamp(elapsedMs, 0, MaxElapsedMs),
            PreviousIntervalDays = outcome.PreviousIntervalDays,
            NewIntervalDays = outcome.IntervalDays,
            EaseFactor = state.EaseFactor,
            WasNew = state.ReviewCount == 1,
            Scheduler = scheduler,
        };
    }
}
