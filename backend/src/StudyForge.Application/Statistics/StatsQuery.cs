namespace StudyForge.Application.Statistics;

/// <summary>Filters shared by the statistics endpoints.</summary>
/// <param name="Days">Length of the period in days, ending today (1–365).</param>
/// <param name="DeckId">Only this deck; <c>null</c> = all decks.</param>
/// <param name="TimeZone">IANA time zone of the student's calendar, e.g. <c>Europe/Kyiv</c>; UTC when missing.</param>
public sealed record StatsQuery(int Days = StatsQuery.DefaultDays, Guid? DeckId = null, string? TimeZone = null)
{
    /// <summary>Default period.</summary>
    public const int DefaultDays = 30;

    /// <summary>Longest period.</summary>
    public const int MaxDays = 365;
}
