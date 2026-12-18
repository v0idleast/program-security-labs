using StudyForge.Domain.Groups;

namespace StudyForge.Application.Groups;

/// <summary>A group as its members see it.</summary>
/// <param name="Id">Group id.</param>
/// <param name="Name">Group name.</param>
/// <param name="Role">Role of the caller.</param>
/// <param name="JoinCode">Code for inviting others; only the owner gets it.</param>
/// <param name="Members">The owner first, then in order of joining.</param>
/// <param name="Decks">Shared decks, last shared first.</param>
public sealed record GroupDto(
    Guid Id,
    string Name,
    GroupRole Role,
    string? JoinCode,
    IReadOnlyList<GroupMemberDto> Members,
    IReadOnlyList<SharedDeckDto> Decks);
