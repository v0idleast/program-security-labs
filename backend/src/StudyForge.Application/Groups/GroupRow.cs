namespace StudyForge.Application.Groups;

/// <summary>A group in a member's list, counted by the database.</summary>
/// <param name="Id">Group id.</param>
/// <param name="Name">Group name.</param>
/// <param name="OwnerId">Owner.</param>
/// <param name="MemberCount">Members including the owner.</param>
/// <param name="DeckCount">Shared decks the member can see.</param>
public sealed record GroupRow(Guid Id, string Name, Guid OwnerId, int MemberCount, int DeckCount);
