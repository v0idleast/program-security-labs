using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Statistics;

namespace StudyForge.Application.Statistics;

/// <summary>Finds the calendar of a student from the time zone their browser sends with a request.</summary>
public static class StudyCalendars
{
    /// <summary>The calendar of a time zone; UTC when none is given.</summary>
    /// <param name="timeZone">IANA name, e.g. <c>Europe/Kyiv</c>.</param>
    /// <exception cref="DomainValidationException">There is no such time zone.</exception>
    public static StudyCalendar For(string? timeZone)
    {
        if (string.IsNullOrWhiteSpace(timeZone))
        {
            return StudyCalendar.Utc;
        }

        return TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone)
            ? new StudyCalendar(zone)
            : throw new DomainValidationException("timeZone", "Unknown time zone. Use an IANA name such as Europe/Kyiv.");
    }
}
