using StudyForge.Domain.Groups;

namespace StudyForge.Application.Groups;

/// <summary>A group in the caller's list.</summary>
/// <param name="Id">Group id.</param>
/// <param name="Name">Group name.</param>
/// <param name="Role">Role of the caller.</param>
/// <param name="MemberCount">Members including the owner.</param>
/// <param name="DeckCount">Shared decks the caller can see.</param>
public sealed record GroupSummaryDto(Guid Id, string Name, GroupRole Role, int MemberCount, int DeckCount);
