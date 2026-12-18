using System.ComponentModel.DataAnnotations;
using StudyForge.Domain.Cards;

namespace StudyForge.Application.Cards;

/// <summary>A hand-written card to add to one of the caller's decks.</summary>
/// <param name="DeckId">Target deck.</param>
/// <param name="Content">Kind and content of the card.</param>
/// <param name="Explanation">Optional explanation shown after answering (up to 1000 characters).</param>
public sealed record CreateCardRequest(
    Guid DeckId,
    [Required] CardContent Content,
    [StringLength(Card.ExplanationMaxLength)] string? Explanation);
