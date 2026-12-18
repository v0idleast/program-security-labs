using StudyForge.Domain.Quizzes;

namespace StudyForge.Application.Quizzes;

/// <summary>A quiz in the history of a deck.</summary>
/// <param name="Id">Quiz id.</param>
/// <param name="Status">State.</param>
/// <param name="QuestionCount">Number of questions.</param>
/// <param name="Score">Correct answers; <c>null</c> until graded.</param>
/// <param name="Percent">Score in percent; <c>null</c> until graded.</param>
/// <param name="StartedAt">When it was started (UTC).</param>
/// <param name="ExpiresAt">Until when it can be submitted (UTC).</param>
/// <param name="FinishedAt">When it was submitted or abandoned (UTC).</param>
public sealed record QuizSummaryDto(
    Guid Id,
    QuizStatus Status,
    int QuestionCount,
    int? Score,
    int? Percent,
    DateTimeOffset? StartedAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? FinishedAt)
{
    /// <summary>Maps a quiz.</summary>
    public static QuizSummaryDto From(Quiz quiz) =>
        new(quiz.Id, quiz.Status, quiz.QuestionCount, quiz.Score, quiz.Percent, quiz.StartedAt, quiz.ExpiresAt, quiz.FinishedAt);
}
