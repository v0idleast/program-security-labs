namespace StudyForge.Application.Groups;

/// <summary>One member on the leaderboard.</summary>
/// <param name="Rank">Place; equal results share it.</param>
/// <param name="UserId">Member id.</param>
/// <param name="DisplayName">Name.</param>
/// <param name="Reviews">Cards reviewed this week, in all decks.</param>
/// <param name="Streak">Current streak in days.</param>
/// <param name="IsMe">Whether this is the caller.</param>
public sealed record LeaderboardEntryDto(int Rank, Guid UserId, string DisplayName, int Reviews, int Streak, bool IsMe);
