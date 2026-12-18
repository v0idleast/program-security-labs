using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auth;

namespace StudyForge.Api.Auth;

/// <summary>Issues HMAC-SHA256 signed JWT access tokens.</summary>
public sealed class JwtAccessTokenIssuer(JwtSettings settings, SymmetricSecurityKey signingKey, IClock clock) : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken Issue(UserAccount account)
    {
        var now = clock.UtcNow;
        var expiresAt = now.AddMinutes(settings.AccessTokenMinutes);

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim(StudyForgeClaims.UserId, account.Id.ToString()),
                new Claim(StudyForgeClaims.Email, account.Email),
                new Claim(StudyForgeClaims.Name, account.DisplayName),
                new Claim(StudyForgeClaims.Role, account.Role),
                new Claim(StudyForgeClaims.SessionStamp, account.SessionStamp),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
        });

        return new AccessToken(token, expiresAt);
    }
}
