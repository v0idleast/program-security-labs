using StudyForge.Domain.Quizzes;

namespace StudyForge.Application.Quizzes;

/// <summary>A quiz with its questions.</summary>
/// <param name="DeckId">Deck the quiz was made from; <c>null</c> once it is deleted.</param>
/// <param name="DeckTitle">Name of that deck; <c>null</c> once it is deleted.</param>
/// <param name="Summary">State, score and times.</param>
/// <param name="Questions">Questions in order; none once the deck is deleted.</param>
public sealed record QuizDto(Guid? DeckId, string? DeckTitle, QuizSummaryDto Summary, IReadOnlyList<QuizQuestionDto> Questions)
{
    /// <summary>Maps a quiz loaded with its questions.</summary>
    public static QuizDto From(Quiz quiz, string? deckTitle) => new(
        quiz.DeckId,
        deckTitle,
        QuizSummaryDto.From(quiz),
        [.. quiz.Questions.OrderBy(q => q.Order).Select(q => QuizQuestionDto.From(quiz, q))]);
}
