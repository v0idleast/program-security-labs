namespace StudyForge.Application.Statistics;

/// <summary>Read-only statistics queries; counting happens in the database.</summary>
public interface IStatsRepository
{
    /// <summary>Counts the student's reviews in <c>[from, to)</c> per 15-minute slot, deck and grade.</summary>
    Task<IReadOnlyList<ReviewActivityRow>> ListActivityAsync(
        Guid userId, Guid? deckId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    /// <summary>All 15-minute slots (UTC starts) in which the student ever reviewed a card.</summary>
    Task<IReadOnlyList<DateTimeOffset>> ListActiveSlotsAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>The student's graded quizzes finished in <c>[from, to)</c>, oldest first.</summary>
    Task<IReadOnlyList<QuizAttemptDto>> ListQuizAttemptsAsync(
        Guid userId, Guid? deckId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    /// <summary>Counts started cards in active decks due before each limit (the rule of the review queue).</summary>
    Task<DueCounts> CountDueAsync(
        Guid ownerId, Guid? deckId, DateTimeOffset endOfToday, DateTimeOffset endOfWeek, CancellationToken cancellationToken);

    /// <summary>Review results since <paramref name="since"/> per material section, for existing cards.</summary>
    Task<IReadOnlyList<SectionGradesRow>> ListSectionGradesAsync(
        Guid userId, Guid? deckId, DateTimeOffset since, CancellationToken cancellationToken);
}
