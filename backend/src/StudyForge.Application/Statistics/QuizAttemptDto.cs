using StudyForge.Domain.Statistics;

namespace StudyForge.Application.Statistics;

/// <summary>A completed (graded) quiz. <c>DeckId</c> and <c>DeckTitle</c> are <c>null</c> once the deck is deleted: the result stays, the name goes.</summary>
/// <param name="Id">Quiz id.</param>
/// <param name="DeckId">Deck of the quiz; <c>null</c> once the deck is deleted.</param>
/// <param name="DeckTitle">Deck name; <c>null</c> once the deck is deleted.</param>
/// <param name="Score">Right answers.</param>
/// <param name="QuestionCount">Questions in the quiz.</param>
/// <param name="FinishedAt">When the quiz was graded (UTC).</param>
public sealed record QuizAttemptDto(Guid Id, Guid? DeckId, string? DeckTitle, int Score, int QuestionCount, DateTimeOffset FinishedAt)
{
    /// <summary>Score as a percentage.</summary>
    public int Percent => Percentage.Of(Score, QuestionCount) ?? 0;
}
