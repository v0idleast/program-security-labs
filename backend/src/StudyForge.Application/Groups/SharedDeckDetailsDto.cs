namespace StudyForge.Application.Groups;

/// <summary>Read-only view of a shared deck.</summary>
/// <param name="GroupName">Group it is seen through.</param>
/// <param name="Deck">The deck.</param>
/// <param name="Cards">Its accepted cards, oldest first.</param>
public sealed record SharedDeckDetailsDto(string GroupName, SharedDeckDto Deck, IReadOnlyList<SharedCardDto> Cards);
