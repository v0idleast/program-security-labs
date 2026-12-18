namespace StudyForge.Domain.Groups;

/// <summary>What a student may do in a study group.</summary>
public enum GroupRole
{
    /// <summary>Sees the group, shares own decks, copies shared ones and may leave.</summary>
    Member,

    /// <summary>Created the group: also invites, removes members, ends any sharing, renames and deletes the group.</summary>
    Owner,
}
