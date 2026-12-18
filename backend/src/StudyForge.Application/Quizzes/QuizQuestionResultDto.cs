namespace StudyForge.Application.Quizzes;

/// <summary>The graded part of a question.</summary>
/// <param name="IsCorrect">Verdict.</param>
/// <param name="CorrectAnswers">The right answer: one text, or one per gap of a cloze question.</param>
/// <param name="Explanation">Explanation copied from the card.</param>
/// <param name="CardId">Source card; <c>null</c> once deleted.</param>
public sealed record QuizQuestionResultDto(bool IsCorrect, IReadOnlyList<string> CorrectAnswers, string? Explanation, Guid? CardId);
