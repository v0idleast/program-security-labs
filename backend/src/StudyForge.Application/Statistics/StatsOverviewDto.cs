using StudyForge.Domain.Statistics;

namespace StudyForge.Application.Statistics;

/// <summary>Learning statistics of the signed-in student.</summary>
/// <param name="From">First calendar day of the period.</param>
/// <param name="To">Last calendar day (today).</param>
/// <param name="HasHistory">Whether there is any study history yet: a review ever, or a quiz completed in the period.</param>
/// <param name="Due">What there is to study now.</param>
/// <param name="Streak">Over the whole history and all decks, whatever the filters.</param>
/// <param name="Cards">Cards of active decks (or of the chosen deck).</param>
/// <param name="Reviews">Review totals of the period.</param>
/// <param name="Days">Every day of the period, also those without reviews.</param>
/// <param name="Quizzes">Quiz totals of the period.</param>
/// <param name="Decks">Active decks, then archived ones.</param>
/// <param name="QuizAttempts">Completed quizzes of the period, oldest first.</param>
public sealed record StatsOverviewDto(
    DateOnly From,
    DateOnly To,
    bool HasHistory,
    DueDto Due,
    StudyStreak Streak,
    CardProgressDto Cards,
    ReviewTotalsDto Reviews,
    IReadOnlyList<DayActivityDto> Days,
    QuizTotalsDto Quizzes,
    IReadOnlyList<QuizAttemptDto> QuizAttempts,
    IReadOnlyList<DeckStatsDto> Decks);
