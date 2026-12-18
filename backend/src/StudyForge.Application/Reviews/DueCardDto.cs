using StudyForge.Application.Cards;
using StudyForge.Domain.Cards;

namespace StudyForge.Application.Reviews;

/// <summary>A card in the review queue.</summary>
/// <param name="CardId">Card id.</param>
/// <param name="DeckId">Deck id.</param>
/// <param name="DeckTitle">Deck name.</param>
/// <param name="Kind">Card kind.</param>
/// <param name="Status">Lifecycle state (New, Learning or Mature).</param>
/// <param name="Front">Question side as plain text.</param>
/// <param name="Back">Answer side as plain text.</param>
/// <param name="Explanation">Optional explanation shown with the answer.</param>
/// <param name="Content">Kind-specific content (options of a multiple-choice card, cloze gaps).</param>
/// <param name="IsNew">Whether the card has never been reviewed.</param>
/// <param name="IntervalDays">Current interval (0 for a new card).</param>
/// <param name="EaseFactor">Current ease factor.</param>
/// <param name="Repetitions">Successful reviews in a row.</param>
/// <param name="DueAt">Due date (UTC); <c>null</c> for a new card.</param>
/// <param name="Grades">Interval each grade button would give.</param>
public sealed record DueCardDto(
    Guid CardId,
    Guid DeckId,
    string DeckTitle,
    CardKind Kind,
    CardStatus Status,
    string Front,
    string Back,
    string? Explanation,
    CardContent Content,
    bool IsNew,
    int IntervalDays,
    double EaseFactor,
    int Repetitions,
    DateTimeOffset? DueAt,
    IReadOnlyList<GradePreviewDto> Grades);
