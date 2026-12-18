namespace StudyForge.Application.Cards;

/// <summary>Accepts several drafts of one deck at once.</summary>
/// <param name="DeckId">Deck whose drafts are accepted.</param>
/// <param name="CardIds">Drafts to accept; <c>null</c> accepts every draft of the deck.</param>
public sealed record BulkAcceptRequest(Guid DeckId, IReadOnlyList<Guid>? CardIds);
