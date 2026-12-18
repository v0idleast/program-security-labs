using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auth;

namespace StudyForge.Api.Auth;

/// <summary>
/// Challenges as signed tokens, so nothing has to be stored for a sign-in that is never finished. They have an audience of their own:
/// a challenge is refused as an access token, and an access token as a challenge.
/// </summary>
public sealed class JwtTwoFactorChallengeIssuer(JwtSettings settings, SymmetricSecurityKey signingKey, IClock clock) : ITwoFactorChallengeIssuer
{
    /// <summary>Time to open the app and type the code.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly JsonWebTokenHandler _handler = new() { MapInboundClaims = false };

    private string Audience => settings.Audience + ":second-factor";

    /// <inheritdoc/>
    public TwoFactorChallenge Issue(UserAccount account)
    {
        var now = clock.UtcNow;
        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = (now + Lifetime).UtcDateTime,
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim(StudyForgeClaims.UserId, account.Id.ToString()),
                new Claim(StudyForgeClaims.SessionStamp, account.SessionStamp),
            ]),
        });
        return new TwoFactorChallenge(token, now + Lifetime);
    }

    /// <inheritdoc/>
    public async Task<ChallengedAccount?> ReadAsync(string token)
    {
        var result = await _handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = settings.Issuer,
            ValidAudience = Audience,
            IssuerSigningKey = signingKey,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuerSigningKey = true,
            RequireExpirationTime = true,
            LifetimeValidator = (notBefore, expires, _, _) => expires > clock.UtcNow.UtcDateTime && notBefore <= clock.UtcNow.UtcDateTime,
        });
        return result.IsValid
            && Guid.TryParse(result.ClaimsIdentity.FindFirst(StudyForgeClaims.UserId)?.Value, out var userId)
            && result.ClaimsIdentity.FindFirst(StudyForgeClaims.SessionStamp)?.Value is { } stamp
                ? new ChallengedAccount(userId, stamp)
                : null;
    }
}
