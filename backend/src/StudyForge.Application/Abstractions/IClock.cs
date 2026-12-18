namespace StudyForge.Application.Abstractions;

/// <summary>
/// Source of the current time. Application and domain code never read the system clock directly,
/// so scheduling logic (SM-2 due dates, quotas, streaks) can be tested with a fixed time.
/// </summary>
public interface IClock
{
    /// <summary>Current moment in UTC.</summary>
    DateTimeOffset UtcNow { get; }
}
