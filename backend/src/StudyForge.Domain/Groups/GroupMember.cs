using StudyForge.Domain.Common;

namespace StudyForge.Domain.Groups;

/// <summary>Membership of one student in a <see cref="StudyGroup"/>; changed only through the group.</summary>
public sealed class GroupMember : Entity
{
    private GroupMember()
    {
    }

    internal GroupMember(Guid groupId, Guid userId, DateTimeOffset now)
    {
        GroupId = groupId;
        UserId = userId;
        JoinedAt = now;
    }

    /// <summary>The group.</summary>
    public Guid GroupId { get; private set; }

    /// <summary>The student.</summary>
    public Guid UserId { get; private set; }

    /// <summary>When the student joined (UTC).</summary>
    public DateTimeOffset JoinedAt { get; private set; }
}
