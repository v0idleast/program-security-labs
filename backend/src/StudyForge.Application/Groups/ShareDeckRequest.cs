namespace StudyForge.Application.Groups;

/// <summary>Request to share a deck with a group.</summary>
/// <param name="DeckId">One of the caller's own active decks.</param>
public sealed record ShareDeckRequest(Guid DeckId);
