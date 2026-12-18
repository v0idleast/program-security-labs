namespace StudyForge.Domain.Statistics;

/// <summary>
/// Maps UTC instants to the student's calendar days. Days follow the time zone's rules, so a day may have 23 or 25 hours.
/// </summary>
/// <remarks>Used for everything a student sees as "today": due cards, the daily number of new cards, streak and charts.</remarks>
/// <param name="zone">The student's time zone.</param>
public sealed class StudyCalendar(TimeZoneInfo zone)
{
    /// <summary>Days that start at midnight UTC.</summary>
    public static readonly StudyCalendar Utc = new(TimeZoneInfo.Utc);

    /// <summary>The calendar day an instant falls on.</summary>
    public DateOnly DateOf(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);

    /// <summary>The first instant of a calendar day, in UTC.</summary>
    public DateTimeOffset StartOf(DateOnly day) => ToInstant(day.ToDateTime(TimeOnly.MinValue));

    /// <summary>The first instant after the day that contains <paramref name="instant"/>, in UTC.</summary>
    public DateTimeOffset EndOfDay(DateTimeOffset instant) => StartOf(DateOf(instant).AddDays(1));

    /// <summary>
    /// The same time of day a number of calendar days later, in UTC. Unlike adding 24 hours this always reaches the wanted day, also when
    /// the clocks change in between.
    /// </summary>
    public DateTimeOffset AddDays(DateTimeOffset instant, int days) =>
        ToInstant(DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(instant, zone).DateTime.AddDays(days), DateTimeKind.Unspecified));

    private DateTimeOffset ToInstant(DateTime local)
    {
        // Clocks may skip a time (the next one that exists counts) …
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(15);
        }

        // … or show it twice (the first one counts, which has the larger offset).
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
