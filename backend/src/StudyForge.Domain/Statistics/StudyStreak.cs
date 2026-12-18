namespace StudyForge.Domain.Statistics;

/// <summary>Consecutive calendar days with at least one review.</summary>
/// <param name="Current">Streak still alive: it ends today, or yesterday when nothing was reviewed today yet.</param>
/// <param name="Longest">Longest streak ever.</param>
/// <param name="StudiedToday">Whether today already counts.</param>
public sealed record StudyStreak(int Current, int Longest, bool StudiedToday)
{
    /// <summary>Calculates the streak from the days with reviews (any order, repeats allowed).</summary>
    /// <param name="studyDays">Days with at least one review, in the student's calendar.</param>
    /// <param name="today">Today in the same calendar; later days are ignored.</param>
    public static StudyStreak From(IEnumerable<DateOnly> studyDays, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(studyDays);

        var longest = 0;
        var run = 0;
        DateOnly? last = null;
        foreach (var day in studyDays.Where(d => d <= today).Distinct().Order())
        {
            run = last?.AddDays(1) == day ? run + 1 : 1;
            longest = Math.Max(longest, run);
            last = day;
        }

        var alive = last >= today.AddDays(-1);
        return new StudyStreak(alive ? run : 0, longest, last == today);
    }
}
