using StudyForge.Application.Abstractions;

namespace StudyForge.Infrastructure.Time;

/// <summary><see cref="IClock"/> backed by the machine clock.</summary>
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
