using StudyForge.Domain.Common;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Users;

/// <summary>
/// A long-lived credential that lets a signed-in user obtain new short-lived access tokens.
/// Only a hash of the secret value is stored. Tokens are single-use: every refresh revokes the
/// presented token and links it to its replacement (rotation), so presenting a revoked token
/// again is a sign that it was stolen.
/// </summary>
/// <remarks>States: <c>Active → Revoked</c>, and <c>Active → Expired</c> by time.</remarks>
public sealed class RefreshToken : Entity
{
    private RefreshToken()
    {
        TokenHash = string.Empty;
    }

    /// <summary>Owner of the token.</summary>
    public Guid UserId { get; private set; }

    /// <summary>SHA-256 hash (hex) of the secret token value.</summary>
    public string TokenHash { get; private set; }

    /// <summary>When the token was issued (UTC).</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the token stops being accepted (UTC).</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>When the token was revoked, or <c>null</c> while it is not revoked.</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>The token issued in exchange for this one during rotation, if any.</summary>
    public Guid? ReplacedByTokenId { get; private set; }

    /// <summary>Whether the token has been revoked.</summary>
    public bool IsRevoked => RevokedAt is not null;

    /// <summary>Issues a new active token.</summary>
    /// <param name="userId">Owner of the token.</param>
    /// <param name="tokenHash">Hash of the secret value handed to the client.</param>
    /// <param name="now">Current time (UTC).</param>
    /// <param name="lifetime">How long the token stays valid; must be positive.</param>
    public static RefreshToken Issue(Guid userId, string tokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("A refresh token must belong to a user.", nameof(userId));
        }

        if (lifetime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), "Lifetime must be positive.");
        }

        return new RefreshToken
        {
            UserId = userId,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now + lifetime,
        };
    }

    /// <summary>Whether the token is neither revoked nor expired at <paramref name="now"/>.</summary>
    public bool IsActive(DateTimeOffset now) => !IsRevoked && now < ExpiresAt;

    /// <summary>Revokes the token (logout, rotation or suspected theft).</summary>
    /// <param name="now">Current time (UTC).</param>
    /// <param name="replacedByTokenId">The token issued in its place, when revoked by rotation.</param>
    /// <exception cref="InvalidStateTransitionException">The token is already revoked.</exception>
    public void Revoke(DateTimeOffset now, Guid? replacedByTokenId = null)
    {
        if (IsRevoked)
        {
            throw new InvalidStateTransitionException(nameof(RefreshToken), "Revoked", nameof(Revoke));
        }

        RevokedAt = now;
        ReplacedByTokenId = replacedByTokenId;
    }
}
