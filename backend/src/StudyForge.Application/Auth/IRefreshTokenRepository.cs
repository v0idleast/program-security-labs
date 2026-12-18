using StudyForge.Domain.Users;

namespace StudyForge.Application.Auth;

/// <summary>Persistence port for <see cref="RefreshToken"/>.</summary>
public interface IRefreshTokenRepository
{
    /// <summary>Stages a new token for insertion.</summary>
    void Add(RefreshToken token);

    /// <summary>Finds a token by the hash of its secret value, or returns <c>null</c>.</summary>
    Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>Returns the user's tokens that are not revoked yet.</summary>
    Task<IReadOnlyList<RefreshToken>> ListUnrevokedForUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Finds a token by id as it is in the database now, or returns <c>null</c>.</summary>
    Task<RefreshToken?> ReloadAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Persists staged changes.</summary>
    /// <exception cref="Exceptions.ConcurrentChangeException">A token was revoked by another request first. Nothing is saved.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
