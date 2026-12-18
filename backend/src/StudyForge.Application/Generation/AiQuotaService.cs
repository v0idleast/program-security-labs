using StudyForge.Application.Abstractions;

namespace StudyForge.Application.Generation;

/// <summary>Daily limit of AI cards per student; a day starts at UTC midnight.</summary>
public sealed class AiQuotaService(IGenerationJobRepository jobs, IAiQuotaStore store, AiSettings settings, IClock clock)
{
    /// <summary>Limit and usage of a student today.</summary>
    public async Task<AiQuotaDto> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var limit = await store.GetDailyLimitAsync(userId, cancellationToken) ?? settings.DailyCardQuota;
        var midnight = new DateTimeOffset(clock.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
        var used = await jobs.CountAiCardsSinceAsync(userId, midnight, cancellationToken);
        return new AiQuotaDto(limit, used, Math.Max(0, limit - used));
    }
}
