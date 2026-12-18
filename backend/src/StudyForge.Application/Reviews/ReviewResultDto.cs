using StudyForge.Domain.Cards;

namespace StudyForge.Application.Reviews;

/// <summary>The card's schedule after a review.</summary>
/// <param name="CardId">Reviewed card.</param>
/// <param name="Grade">Grade given.</param>
/// <param name="Status">Card state after the review (Learning or Mature).</param>
/// <param name="PreviousIntervalDays">Interval before the review.</param>
/// <param name="IntervalDays">New interval.</param>
/// <param name="EaseFactor">New ease factor.</param>
/// <param name="Repetitions">Successful reviews in a row.</param>
/// <param name="DueAt">Next due date (UTC).</param>
public sealed record ReviewResultDto(
    Guid CardId,
    int Grade,
    CardStatus Status,
    int PreviousIntervalDays,
    int IntervalDays,
    double EaseFactor,
    int Repetitions,
    DateTimeOffset DueAt);
