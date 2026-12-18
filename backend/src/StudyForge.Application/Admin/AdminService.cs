using System.Globalization;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Application.Auth;
using StudyForge.Application.Generation;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Generation;
using StudyForge.Domain.Users;

namespace StudyForge.Application.Admin;

/// <summary>Administration: accounts, blocking, AI limits, usage and provider status.</summary>
/// <remarks>
/// The API lets only administrators in. Changes check that again inside their exclusive transaction: an administrator who has just
/// been blocked changes nothing any more. Together with "nobody blocks themselves" this means that whoever blocks an account is an
/// active administrator afterwards, so at least one always remains, even when two administrators block each other at once.
/// </remarks>
public sealed class AdminService(
    IAdminStore store,
    IRefreshTokenRepository refreshTokens,
    ITwoFactorRepository twoFactors,
    IAiModelCatalog catalog,
    IGenerationJobRepository jobs,
    GenerationStopper stopper,
    IGenerationQueue queue,
    AiSettings settings,
    AuditTrail audit,
    ICurrentUser currentUser,
    IClock clock)
{
    /// <summary>Why administrators cannot block themselves.</summary>
    public const string OwnAccountMessage = "You cannot block your own account, so that an administrator always remains.";

    /// <summary>Why administrators cannot remove their own second factor.</summary>
    public const string OwnTwoFactorMessage = "Another administrator has to reset your two-factor sign-in.";

    /// <summary>Why a change is refused to somebody who has just lost their rights.</summary>
    public const string NotAdministratorMessage = "You are not an administrator any more.";

    /// <summary>Returns one page of accounts by email.</summary>
    public async Task<PagedResult<AdminUserDto>> ListUsersAsync(UserQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var term = query.Search?.Trim() ?? string.Empty;

        // Filtered here, not in SQL: SQLite ignores letter case only for Latin letters, so "іван" would not find "Іван".
        var matches = (await store.ListUsersAsync(cancellationToken))
            .Where(u => (query.Blocked is null || u.IsBlocked == query.Blocked)
                        && (query.Role is null || u.Role == query.Role)
                        && (u.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || u.Email.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(u => u.Email, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var page = await ToDtosAsync([.. matches.Skip(query.CountBefore()).Take(query.PageSize)], cancellationToken);
        return new PagedResult<AdminUserDto>(page, matches.Count, query.Page, query.PageSize);
    }

    /// <summary>Returns one account.</summary>
    /// <exception cref="EntityNotFoundException">No such account.</exception>
    public async Task<AdminUserDto> GetUserAsync(Guid userId, CancellationToken cancellationToken) =>
        (await ToDtosAsync([await FindAsync(userId, cancellationToken)], cancellationToken))[0];

    /// <summary>
    /// Blocks an account: it cannot sign in, everything it is signed in to ends at once, its card generation is cancelled, and decks it shared
    /// are hidden from its groups until it is unblocked.
    /// </summary>
    /// <exception cref="EntityNotFoundException">No such account.</exception>
    /// <exception cref="DomainConflictException">It is the caller's own account.</exception>
    public async Task<AdminUserDto> BlockAsync(Guid userId, CancellationToken cancellationToken)
    {
        Guid? cancelledJob = null;
        var user = await SetBlockedAsync(
            userId, true, AuditAction.BlockUser, async () => cancelledJob = await stopper.CancelActiveAsync(userId, cancellationToken), cancellationToken);
        if (cancelledJob is { } jobId)
        {
            queue.Interrupt(jobId); // after the commit: the worker then finds the job cancelled
        }

        return user;
    }

    /// <summary>Unblocks an account; its owner has to sign in again.</summary>
    /// <exception cref="EntityNotFoundException">No such account.</exception>
    public Task<AdminUserDto> UnblockAsync(Guid userId, CancellationToken cancellationToken) =>
        SetBlockedAsync(userId, false, AuditAction.UnblockUser, () => Task.CompletedTask, cancellationToken);

    /// <summary>
    /// Removes the second factor of somebody who lost the phone and the recovery codes, and ends their sessions. The password is still needed, and
    /// the administrator does not learn it.
    /// </summary>
    /// <exception cref="EntityNotFoundException">No such account.</exception>
    /// <exception cref="DomainConflictException">It is the caller's own account.</exception>
    public Task<AdminUserDto> ResetTwoFactorAsync(Guid userId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, AuditAction.ResetTwoFactor, async user =>
        {
            if (user.Id == currentUser.UserId)
            {
                throw new DomainConflictException(OwnTwoFactorMessage);
            }

            if (await twoFactors.FindAsync(userId, cancellationToken) is not { IsEnabled: true } twoFactor)
            {
                return; // repeated click
            }

            twoFactors.Remove(twoFactor);
            await store.RenewSessionStampAsync(userId, cancellationToken);
            await EndSessionsAsync(userId, cancellationToken);
            Record(AuditAction.ResetTwoFactor, userId, null);
        }, cancellationToken);

    /// <summary>Sets how many AI cards an account may make per day; a running job notices at its next step.</summary>
    /// <exception cref="EntityNotFoundException">No such account.</exception>
    public Task<AdminUserDto> SetAiQuotaAsync(Guid userId, SetAiQuotaRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ChangeAsync(userId, AuditAction.ChangeAiLimit, async user =>
        {
            if (user.DailyAiQuota == request.DailyAiQuota)
            {
                return;
            }

            await store.SetDailyAiQuotaAsync(userId, request.DailyAiQuota, cancellationToken);
            Record(AuditAction.ChangeAiLimit, userId, $"AI cards per day: {Describe(user.DailyAiQuota)} → {Describe(request.DailyAiQuota)}");
        }, cancellationToken);
    }

    /// <summary>Reports how much was generated in the last days (UTC).</summary>
    public async Task<UsageDto> GetUsageAsync(int days, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var first = today.AddDays(1 - days);
        var rows = await store.ListGenerationAsync(new DateTimeOffset(first, TimeOnly.MinValue, TimeSpan.Zero), cancellationToken);
        var byDay = rows.ToLookup(r => DateOnly.FromDateTime(r.CreatedAt.UtcDateTime));
        return new UsageDto(
            await store.CountTotalsAsync(cancellationToken),
            rows.Count,
            rows.Count(r => r.Status == GenerationJobStatus.Failed),
            rows.Count(r => r.UsedFallback),
            rows.Sum(r => r.AiCards),
            rows.Sum(r => r.RuleCards),
            (long)rows.Sum(r => r.StartedAt is { } start && r.FinishedAt is { } end ? (end - start).TotalSeconds : 0),
            rows.Sum(r => (long)r.InputTokens),
            rows.Sum(r => (long)r.OutputTokens),
            [.. Enumerable.Range(0, days)
                .Select(first.AddDays)
                .Select(day => new UsageDayDto(day, byDay[day].Sum(r => r.AiCards), byDay[day].Sum(r => r.RuleCards)))],
            [.. rows
                .Where(r => r.Model is not null)
                .GroupBy(r => r.Model!)
                .Select(g => new ModelUsageDto(g.Key, g.Count(), g.Sum(r => r.AiCards)))
                .OrderByDescending(m => m.AiCards)
                .ThenBy(m => m.Model, StringComparer.Ordinal)]);
    }

    /// <summary>Reports whether the AI provider works, its models and the limits in force.</summary>
    public async Task<AdminAiDto> GetAiAsync(CancellationToken cancellationToken)
    {
        var availability = await catalog.CheckAsync(cancellationToken);
        return new AdminAiDto(
            catalog.Provider,
            catalog.Provider == GenerationProvider.Claude,
            availability.IsAvailable,
            availability.Reason,
            availability.Models,
            settings.DailyCardQuota,
            settings.MaxCardsPerJob,
            settings.Ollama.RequestTimeoutSeconds,
            (await jobs.ListActiveAsync(cancellationToken)).Count);
    }

    private async Task EndSessionsAsync(Guid userId, CancellationToken cancellationToken)
    {
        foreach (var token in await refreshTokens.ListUnrevokedForUserAsync(userId, cancellationToken))
        {
            token.Revoke(clock.UtcNow);
        }
    }

    private static string Describe(int? quota) => quota?.ToString(CultureInfo.InvariantCulture) ?? "default";

    private Task<AdminUserDto> SetBlockedAsync(
        Guid userId, bool blocked, AuditAction action, Func<Task> alsoChange, CancellationToken cancellationToken) =>
        ChangeAsync(userId, action, async user =>
        {
            if (user.Id == currentUser.UserId)
            {
                throw new DomainConflictException(OwnAccountMessage);
            }

            if (user.IsBlocked == blocked)
            {
                return; // repeated click: nothing to do and nothing to record
            }

            await store.SetBlockedAsync(userId, blocked, cancellationToken);

            // When unblocking too: a sign-in that met the blocking may have left a session behind.
            await EndSessionsAsync(userId, cancellationToken);

            await alsoChange();
            Record(action, userId, null);
        }, cancellationToken);

    private async Task<AdminUserDto> ChangeAsync(Guid userId, AuditAction action, Func<ManagedUser, Task> change, CancellationToken cancellationToken)
    {
        try
        {
            await store.ExclusivelyAsync(async () =>
            {
                var caller = await store.FindUserAsync(currentUser.UserId, cancellationToken);
                if (caller is not { IsBlocked: false, Role: UserRoles.Admin })
                {
                    throw new AccessDeniedException(NotAdministratorMessage);
                }

                await change(await FindAsync(userId, cancellationToken));
            }, cancellationToken);
        }
        catch (DomainException e) when (e is AccessDeniedException or DomainConflictException)
        {
            await audit.RecordDeniedAsync(currentUser.UserId, action, AuditTarget.User, userId, e.Message, cancellationToken);
            throw;
        }

        return await GetUserAsync(userId, cancellationToken);
    }

    private void Record(AuditAction action, Guid userId, string? details) =>
        audit.Record(currentUser.UserId, action, AuditTarget.User, userId, details);

    private async Task<ManagedUser> FindAsync(Guid userId, CancellationToken cancellationToken) =>
        await store.FindUserAsync(userId, cancellationToken) ?? throw new EntityNotFoundException("User", userId);

    private async Task<IReadOnlyList<AdminUserDto>> ToDtosAsync(IReadOnlyList<ManagedUser> users, CancellationToken cancellationToken)
    {
        var midnight = new DateTimeOffset(clock.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
        var used = await store.CountAiCardsAsync([.. users.Select(u => u.Id)], midnight, cancellationToken);
        return [.. users.Select(u => new AdminUserDto(
            u.Id,
            u.Email,
            u.DisplayName,
            u.Role,
            u.IsBlocked,
            u.Id == currentUser.UserId,
            u.DailyAiQuota,
            u.DailyAiQuota ?? settings.DailyCardQuota,
            used.GetValueOrDefault(u.Id),
            u.CreatedAt,
            u.TwoFactorEnabled))];
    }
}
