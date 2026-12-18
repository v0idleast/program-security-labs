using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Reviews;

namespace StudyForge.Application.Reviews;

/// <summary>A card that may be put into a review queue, with its deck and review state.</summary>
/// <param name="Card">The card (reviewable, in an active deck of the student).</param>
/// <param name="Deck">Its deck.</param>
/// <param name="State">Review state; <c>null</c> for a new card.</param>
public sealed record ReviewCandidate(Card Card, Deck Deck, ReviewState? State);
