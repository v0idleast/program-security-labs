namespace StudyForge.Domain.Users;

/// <summary>
/// Names of the roles a StudyForge account can have. A user has exactly one role;
/// self-registration always creates a <see cref="Student"/>.
/// </summary>
public static class UserRoles
{
    /// <summary>Regular user: manages own decks, reviews cards, takes quizzes.</summary>
    public const string Student = "Student";

    /// <summary>Administrator: manages users, quotas and sees system usage.</summary>
    public const string Admin = "Admin";

    /// <summary>Every role, in the order they are seeded.</summary>
    public static IReadOnlyList<string> All { get; } = [Student, Admin];
}
