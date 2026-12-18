using StudyForge.Domain.Decks;

namespace StudyForge.Application.Groups;

/// <summary>A shared deck with the data around it.</summary>
/// <param name="Deck">The deck.</param>
/// <param name="OwnerName">Display name of its owner.</param>
/// <param name="SharedAt">When it was shared.</param>
/// <param name="CardCount">Accepted cards.</param>
/// <param name="CopyId">The viewer's copy, if any.</param>
public sealed record SharedDeckRow(Deck Deck, string OwnerName, DateTimeOffset SharedAt, int CardCount, Guid? CopyId);
