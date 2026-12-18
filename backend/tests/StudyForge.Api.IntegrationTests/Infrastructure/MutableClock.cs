using StudyForge.Application.Abstractions;

namespace StudyForge.Api.IntegrationTests.Infrastructure;

/// <summary>Clock that starts at the real time and can be moved forward by a test.</summary>
public sealed class MutableClock : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = DateTimeOffset.UtcNow;

    public void Set(DateTimeOffset now) => UtcNow = now;

    public void Advance(TimeSpan by) => UtcNow += by;
}
