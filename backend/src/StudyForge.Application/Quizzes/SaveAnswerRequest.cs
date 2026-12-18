namespace StudyForge.Application.Quizzes;

/// <summary>The answer to one question.</summary>
/// <param name="Values">Typed answer: one text. Cloze: one text per gap. Multiple choice: the zero-based number of the
/// option as text. Empty to clear the answer.</param>
public sealed record SaveAnswerRequest(IReadOnlyList<string>? Values);
