namespace StudyForge.Application.Quizzes;

/// <summary>Final submission of a quiz.</summary>
/// <param name="Answers">Answers that replace the saved ones; questions not listed keep their saved answer.</param>
public sealed record SubmitQuizRequest(IReadOnlyList<QuizAnswerDto>? Answers = null);
