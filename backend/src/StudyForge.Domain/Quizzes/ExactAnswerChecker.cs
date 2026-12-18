namespace StudyForge.Domain.Quizzes;

/// <summary>
/// For numbers, formulas and code, where one different character changes the meaning. Only letter case, spaces,
/// a final full stop and typographic variants (<c>H₂O</c>/<c>H2O</c>, <c>3,14</c>/<c>3.14</c>) are ignored.
/// </summary>
public sealed class ExactAnswerChecker : IAnswerChecker
{
    /// <inheritdoc />
    public bool IsCorrect(string given, string expected)
    {
        var answer = AnswerText.Compact(given);
        return answer.Length > 0 && string.Equals(answer, AnswerText.Compact(expected), StringComparison.Ordinal);
    }
}
