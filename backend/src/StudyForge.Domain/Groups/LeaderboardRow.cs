namespace StudyForge.Domain.Groups;

/// <summary>A place on the leaderboard.</summary>
/// <param name="Rank">Place from 1; members with equal results share it.</param>
/// <param name="Activity">The member and their results.</param>
public sealed record LeaderboardRow(int Rank, MemberActivity Activity);
