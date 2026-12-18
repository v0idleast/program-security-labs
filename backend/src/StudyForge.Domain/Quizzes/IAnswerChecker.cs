namespace StudyForge.Domain.Quizzes;

/// <summary>Strategy that decides whether a student's answer is correct. Pure and deterministic: no AI, clock or randomness.</summary>
public interface IAnswerChecker
{
    /// <summary>Whether <paramref name="given"/> counts as <paramref name="expected"/>. A blank answer is never correct.</summary>
    bool IsCorrect(string given, string expected);
}
