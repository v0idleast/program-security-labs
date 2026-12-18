namespace StudyForge.Application.Statistics;

/// <summary>Statistics of one deck: its cards now, its reviews and quizzes in the period.</summary>
/// <param name="Id">Deck id.</param>
/// <param name="Title">Deck name.</param>
/// <param name="IsArchived">Whether the deck is archived.</param>
/// <param name="Cards">Cards of the deck per learning state, now.</param>
/// <param name="Reviews">Reviews in the period.</param>
/// <param name="AccuracyPercent">Reviews graded 3 or better / reviews (retention); <c>null</c> without reviews.</param>
/// <param name="Quizzes">Completed quizzes in the period.</param>
/// <param name="QuizAccuracyPercent">Right answers / questions of those quizzes; <c>null</c> without quizzes.</param>
public sealed record DeckStatsDto(
    Guid Id, string Title, bool IsArchived, CardProgressDto Cards, int Reviews, int? AccuracyPercent, int Quizzes, int? QuizAccuracyPercent);
