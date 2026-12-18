namespace StudyForge.Application.Groups;

/// <summary>Who studied most this week.</summary>
/// <param name="WeekStart">Monday the count starts on (UTC).</param>
/// <param name="Entries">All members, best first.</param>
public sealed record LeaderboardDto(DateOnly WeekStart, IReadOnlyList<LeaderboardEntryDto> Entries);
