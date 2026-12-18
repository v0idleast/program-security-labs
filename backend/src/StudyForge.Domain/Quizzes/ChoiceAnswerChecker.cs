using System.Globalization;

namespace StudyForge.Domain.Quizzes;

/// <summary>Multiple choice: both values are zero-based option numbers and must be equal.</summary>
public sealed class ChoiceAnswerChecker : IAnswerChecker
{
    /// <inheritdoc />
    public bool IsCorrect(string given, string expected) =>
        TryParse(given, out var chosen) && TryParse(expected, out var correct) && chosen == correct;

    /// <summary>Reads an option number; only plain digits are accepted.</summary>
    public static bool TryParse(string value, out int index) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out index);
}
