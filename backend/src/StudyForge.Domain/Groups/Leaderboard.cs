namespace StudyForge.Domain.Groups;

/// <summary>Ranks group members by the reviews of the current week, then by streak.</summary>
public static class Leaderboard
{
    /// <summary>Monday of the week a day belongs to.</summary>
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>Sorts members, best first. Equal results share a place and the next one is skipped (1, 2, 2, 4).</summary>
    public static IReadOnlyList<LeaderboardRow> Rank(IEnumerable<MemberActivity> members)
    {
        var sorted = members
            .OrderByDescending(m => m.Reviews)
            .ThenByDescending(m => m.Streak)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.UserId)
            .ToList();
        return [.. sorted.Select(m => new LeaderboardRow(
            1 + sorted.FindIndex(o => (o.Reviews, o.Streak) == (m.Reviews, m.Streak)),
            m))];
    }
}
