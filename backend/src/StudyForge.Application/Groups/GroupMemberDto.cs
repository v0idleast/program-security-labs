using StudyForge.Domain.Groups;

namespace StudyForge.Application.Groups;

/// <summary>A member as the other members see them (no email address).</summary>
/// <param name="UserId">Member id.</param>
/// <param name="DisplayName">Name.</param>
/// <param name="Role">Role in the group.</param>
/// <param name="JoinedAt">When they joined (UTC).</param>
public sealed record GroupMemberDto(Guid UserId, string DisplayName, GroupRole Role, DateTimeOffset JoinedAt);
