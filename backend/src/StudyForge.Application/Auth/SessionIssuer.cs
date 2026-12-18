using StudyForge.Application.Abstractions;
using StudyForge.Domain.Users;

namespace StudyForge.Application.Auth;

/// <summary>Starts and ends sessions. Everything is staged; the caller saves it together with the reason.</summary>
public sealed class SessionIssuer(
    IAccessTokenIssuer accessTokens, IRefreshTokenRepository refreshTokens, RefreshTokenSettings settings, TwoFactorSettings twoFactor, IClock clock)
{
    /// <summary>Makes an access token and a refresh token.</summary>
    public AuthResult Issue(UserAccount account, out RefreshToken stored)
    {
        var secret = RefreshTokenSecret.Generate();
        stored = RefreshToken.Issue(account.Id, RefreshTokenSecret.Hash(secret), clock.UtcNow, settings.Lifetime);
        refreshTokens.Add(stored);
        return new AuthResult(ToDto(account), accessTokens.Issue(account), secret, stored.ExpiresAt);
    }

    /// <summary>Ends every session of an account and starts a new one, for the person who has just proved who they are.</summary>
    public async Task<AuthResult> ReplaceAllAsync(UserAccount account, CancellationToken cancellationToken)
    {
        foreach (var token in await refreshTokens.ListUnrevokedForUserAsync(account.Id, cancellationToken))
        {
            token.Revoke(clock.UtcNow);
        }

        return Issue(account, out _);
    }

    /// <summary>Whether the account may not be without a second factor.</summary>
    public bool NeedsSecondFactor(UserAccount account) => twoFactor.RequiredForAdmins && account.Role == UserRoles.Admin;

    /// <summary>Profile for the client.</summary>
    public UserDto ToDto(UserAccount account) => UserDto.From(account, NeedsSecondFactor(account) && !account.HasSecondFactor);
}
