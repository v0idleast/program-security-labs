using System.ComponentModel.DataAnnotations;
using StudyForge.Domain.Cards;

namespace StudyForge.Application.Cards;

/// <summary>New content of an existing card. The kind must stay the same.</summary>
/// <param name="Content">Kind and content of the card.</param>
/// <param name="Explanation">Optional explanation shown after answering.</param>
public sealed record UpdateCardRequest(
    [Required] CardContent Content,
    [StringLength(Card.ExplanationMaxLength)] string? Explanation);
