using StudyForge.Domain.Statistics;

namespace StudyForge.Application.Statistics;

/// <summary>Completed quizzes of a period; unfinished and abandoned ones are never counted.</summary>
/// <param name="Completed">Number of completed quizzes.</param>
/// <param name="Questions">Questions in them.</param>
/// <param name="Correct">Right answers in them.</param>
/// <param name="AccuracyPercent">Right answers / questions over all of them; <c>null</c> without quizzes.</param>
/// <param name="BestPercent">Best single result.</param>
public sealed record QuizTotalsDto(int Completed, int Questions, int Correct, int? AccuracyPercent, int? BestPercent)
{
    /// <summary>Adds up completed quizzes.</summary>
    public static QuizTotalsDto From(IReadOnlyCollection<QuizAttemptDto> attempts)
    {
        var questions = attempts.Sum(a => a.QuestionCount);
        var correct = attempts.Sum(a => a.Score);
        return new QuizTotalsDto(
            attempts.Count, questions, correct, Percentage.Of(correct, questions), attempts.Count == 0 ? null : attempts.Max(a => a.Percent));
    }
}
