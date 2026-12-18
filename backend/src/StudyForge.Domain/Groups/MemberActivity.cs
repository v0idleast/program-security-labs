namespace StudyForge.Domain.Groups;

/// <summary>What the leaderboard knows about a member.</summary>
/// <param name="UserId">Member.</param>
/// <param name="Name">Display name.</param>
/// <param name="Reviews">Cards reviewed this week.</param>
/// <param name="Streak">Current streak in days.</param>
public sealed record MemberActivity(Guid UserId, string Name, int Reviews, int Streak);
