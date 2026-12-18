namespace StudyForge.Application.Admin;

/// <summary>Accounts and totals for administration. Offers no way to change a role, read learning content or delete an account.</summary>
public interface IAdminStore
{
    /// <summary>Returns all accounts.</summary>
    Task<IReadOnlyList<ManagedUser>> ListUsersAsync(CancellationToken cancellationToken);

    /// <summary>Finds an account as it is in the database now.</summary>
    Task<ManagedUser?> FindUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Blocks or unblocks an account and makes its access tokens invalid. Saved by <see cref="ExclusivelyAsync"/>.</summary>
    Task SetBlockedAsync(Guid userId, bool blocked, CancellationToken cancellationToken);

    /// <summary>Makes the access tokens of an account invalid. Saved by <see cref="ExclusivelyAsync"/>.</summary>
    Task RenewSessionStampAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Sets the daily AI limit of an account. Saved by <see cref="ExclusivelyAsync"/>.</summary>
    Task SetDailyAiQuotaAsync(Guid userId, int? dailyAiQuota, CancellationToken cancellationToken);

    /// <summary>
    /// Runs a change while no other change can run, then saves everything (audit entries too) in one transaction. If the change
    /// throws, nothing is saved.
    /// </summary>
    Task ExclusivelyAsync(Func<Task> change, CancellationToken cancellationToken);

    /// <summary>Counts AI cards per account since a moment.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountAiCardsAsync(
        IReadOnlyCollection<Guid> userIds, DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Returns what generation jobs requested since a moment have used.</summary>
    Task<IReadOnlyList<GenerationUsageRow>> ListGenerationAsync(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Counts what the system holds.</summary>
    Task<SystemTotalsDto> CountTotalsAsync(CancellationToken cancellationToken);
}
