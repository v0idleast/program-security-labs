using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Users;

namespace StudyForge.Application.Auth;

/// <summary>
/// Use cases of account authentication: registration, sign-in, refresh-token rotation, sign-out
/// and reading the current profile.
/// </summary>
public sealed class AuthService(
    IUserAccountStore accounts,
    IAccessTokenIssuer accessTokens,
    IRefreshTokenRepository refreshTokens,
    RefreshTokenSettings refreshTokenSettings,
    AuditTrail audit,
    IClock clock)
{
    private const string InvalidRefreshTokenMessage = "Your session has expired. Please sign in again.";
    private const string BlockedMessage = "This account is blocked. Contact an administrator.";

    /// <summary>
    /// A token rotated this recently may legitimately be presented again by a parallel request
    /// (two browser tabs refreshing at once). That is rejected but not treated as theft.
    /// </summary>
    public static readonly TimeSpan RotationGracePeriod = TimeSpan.FromSeconds(30);

    /// <summary>Creates a student account and signs it in.</summary>
    public async Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var account = await accounts.CreateAsync(
            request.Email.Trim(), request.Password, request.DisplayName.Trim(), UserRoles.Student, cancellationToken);

        audit.Record(account.Id, AuditAction.Register, AuditTarget.User, account.Id);
        return await IssueTokensAsync(account, cancellationToken);
    }

    /// <summary>Signs a user in with email and password.</summary>
    /// <exception cref="AuthenticationFailedException">Wrong credentials or the account is locked out.</exception>
    /// <exception cref="AccessDeniedException">The account is blocked.</exception>
    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var check = await accounts.CheckCredentialsAsync(request.Email.Trim(), request.Password, cancellationToken);
        if (check is { Status: CredentialCheckStatus.Succeeded, Account: { IsBlocked: false } account })
        {
            audit.Record(account.Id, AuditAction.SignIn, AuditTarget.User, account.Id);
            return await IssueTokensAsync(account, cancellationToken);
        }

        var (reason, failure) = check.Status switch
        {
            CredentialCheckStatus.Succeeded => ("The account is blocked.", (Exception)new AccessDeniedException(BlockedMessage)),
            CredentialCheckStatus.LockedOut => (
                "Too many failed attempts.", new AuthenticationFailedException("Too many failed sign-in attempts. Try again in a few minutes.")),
            _ => ("Wrong password.", new AuthenticationFailedException()),
        };
        if (check.Account is { } known)
        {
            // Nothing is recorded for unknown emails: what was typed there may be anything, even a password.
            // Wrong passwords are limited by the lockout.
            await audit.RecordDeniedAsync(
                null, AuditAction.SignIn, AuditTarget.User, known.Id, reason, cancellationToken,
                isLimited: check.Status == CredentialCheckStatus.InvalidCredentials);
        }

        throw failure;
    }

    /// <summary>
    /// Exchanges a refresh token for a new access token and a new refresh token (rotation).
    /// Presenting a token that was already revoked revokes every session of its owner,
    /// because it means the token was copied (except within <see cref="RotationGracePeriod"/> of its rotation).
    /// </summary>
    /// <exception cref="AuthenticationFailedException">The token is unknown, expired or revoked.</exception>
    public async Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        var stored = await FindTokenAsync(refreshToken, cancellationToken)
            ?? throw new AuthenticationFailedException(InvalidRefreshTokenMessage);
        var now = clock.UtcNow;

        if (stored.IsRevoked)
        {
            var benignRace = stored.ReplacedByTokenId is not null && now - stored.RevokedAt < RotationGracePeriod;
            if (!benignRace)
            {
                await RevokeAllForUserAsync(stored.UserId, cancellationToken);
            }

            throw new AuthenticationFailedException(InvalidRefreshTokenMessage);
        }

        if (!stored.IsActive(now))
        {
            throw new AuthenticationFailedException(InvalidRefreshTokenMessage);
        }

        var account = await accounts.FindByIdAsync(stored.UserId, cancellationToken)
            ?? throw new AuthenticationFailedException(InvalidRefreshTokenMessage);
        if (account.IsBlocked)
        {
            await RevokeAllForUserAsync(account.Id, cancellationToken);
            throw new AccessDeniedException(BlockedMessage);
        }

        var result = CreateTokens(account, out var replacement);
        stored.Revoke(now, replacement.Id);
        try
        {
            await refreshTokens.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrentChangeException)
        {
            // The same token was used twice at once (two tabs), or the account was blocked meanwhile: the new tokens were not saved.
            throw new AuthenticationFailedException(InvalidRefreshTokenMessage);
        }

        return result;
    }

    /// <summary>
    /// Revokes the given refresh token. Unknown tokens are ignored. When another tab has just exchanged the token, the new one is revoked,
    /// so signing out always ends the session.
    /// </summary>
    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        var token = await FindTokenAsync(refreshToken, cancellationToken);
        while (token is not null)
        {
            if (token.IsRevoked)
            {
                token = token.ReplacedByTokenId is { } next ? await refreshTokens.ReloadAsync(next, cancellationToken) : null;
                continue;
            }

            try
            {
                token.Revoke(clock.UtcNow);
                await refreshTokens.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (ConcurrentChangeException)
            {
                token = await refreshTokens.ReloadAsync(token.Id, cancellationToken);
            }
        }
    }

    /// <summary>Returns the profile of the given user.</summary>
    /// <exception cref="EntityNotFoundException">The user no longer exists.</exception>
    public async Task<UserDto> GetProfileAsync(Guid userId, CancellationToken cancellationToken)
    {
        var account = await accounts.FindByIdAsync(userId, cancellationToken)
            ?? throw new EntityNotFoundException("User", userId);
        return UserDto.From(account);
    }

    /// <summary>
    /// Tells whether an access token that is otherwise valid may still be used. Asked on every request, so that blocking an account
    /// ends its sessions at once and not when the token runs out.
    /// </summary>
    /// <param name="userId">Account in the token.</param>
    /// <param name="sessionStamp">Session stamp in the token.</param>
    /// <param name="role">Role in the token.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<bool> IsSessionValidAsync(Guid userId, string? sessionStamp, string? role, CancellationToken cancellationToken) =>
        await accounts.FindSessionAsync(userId, cancellationToken) is { IsBlocked: false } session
        && session.SessionStamp == sessionStamp
        && session.Role == role;

    private async Task<AuthResult> IssueTokensAsync(UserAccount account, CancellationToken cancellationToken)
    {
        var result = CreateTokens(account, out _);
        await refreshTokens.SaveChangesAsync(cancellationToken);
        return result;
    }

    private AuthResult CreateTokens(UserAccount account, out RefreshToken stored)
    {
        var secret = RefreshTokenSecret.Generate();
        stored = RefreshToken.Issue(account.Id, RefreshTokenSecret.Hash(secret), clock.UtcNow, refreshTokenSettings.Lifetime);
        refreshTokens.Add(stored);

        return new AuthResult(UserDto.From(account), accessTokens.Issue(account), secret, stored.ExpiresAt);
    }

    private async Task<RefreshToken?> FindTokenAsync(string? refreshToken, CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(refreshToken)
            ? null
            : await refreshTokens.FindByHashAsync(RefreshTokenSecret.Hash(refreshToken), cancellationToken);

    private async Task RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        while (true)
        {
            foreach (var token in await refreshTokens.ListUnrevokedForUserAsync(userId, cancellationToken))
            {
                token.Revoke(clock.UtcNow);
            }

            try
            {
                await refreshTokens.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (ConcurrentChangeException)
            {
                // One of them was exchanged at the same moment: look again, so that its replacement is revoked too.
            }
        }
    }
}
