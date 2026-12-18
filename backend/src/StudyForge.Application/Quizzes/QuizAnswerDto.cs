namespace StudyForge.Application.Quizzes;

/// <summary>An answer in a submission.</summary>
/// <param name="QuestionId">The question.</param>
/// <param name="Values">Same format as <see cref="SaveAnswerRequest.Values"/>.</param>
public sealed record QuizAnswerDto(Guid QuestionId, IReadOnlyList<string>? Values);
