namespace StudyForge.Application.Generation;

/// <summary>Port to what an account may generate.</summary>
public interface IAiQuotaStore
{
    /// <summary>The account's own daily limit, or <c>null</c> when the configured default applies.</summary>
    Task<int?> GetDailyLimitAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Whether the account is blocked, as it is in the database now.</summary>
    Task<bool> IsBlockedAsync(Guid userId, CancellationToken cancellationToken);
}
