namespace StudyForge.Domain.Reviews;

/// <summary>
/// The numbers a scheduler works with. Schedulers are pure functions
/// <c>(SchedulingState, ReviewGrade) → SchedulingState</c>; they do not know the time or the card.
/// </summary>
/// <param name="EaseFactor">SM-2 "E-Factor": how fast intervals grow (≥ 1.3, starts at 2.5).</param>
/// <param name="IntervalDays">Days until the next review; 0 before the first review.</param>
/// <param name="Repetitions">Successful reviews in a row; a lapse resets it to 0.</param>
public sealed record SchedulingState(double EaseFactor, int IntervalDays, int Repetitions)
{
    /// <summary>Ease factor of a card that has never been reviewed.</summary>
    public const double InitialEaseFactor = 2.5;

    /// <summary>Lowest allowed ease factor (keeps hard cards from being shown every day forever).</summary>
    public const double MinEaseFactor = 1.3;

    /// <summary>Upper bound for any interval (100 years) so the due date can never overflow.</summary>
    public const int MaxIntervalDays = 36_500;

    /// <summary>State of a card that has never been reviewed.</summary>
    public static SchedulingState Initial { get; } = new(InitialEaseFactor, 0, 0);
}
