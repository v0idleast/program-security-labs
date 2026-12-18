using StudyForge.Domain.Cards;

namespace StudyForge.Application.Quizzes;

/// <summary>Configuration of a new quiz.</summary>
/// <param name="Count">How many questions (1–50); fewer are used when the deck has fewer suitable cards.</param>
/// <param name="Kinds">Card kinds to use; all kinds when omitted.</param>
public sealed record CreateQuizRequest(int Count = 10, IReadOnlyList<CardKind>? Kinds = null);
