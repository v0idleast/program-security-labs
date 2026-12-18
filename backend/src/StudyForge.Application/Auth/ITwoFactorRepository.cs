using StudyForge.Domain.Users;

namespace StudyForge.Application.Auth;

/// <summary>Persistence port for <see cref="TwoFactorAuth"/>. Changes are saved together with the session changes.</summary>
public interface ITwoFactorRepository
{
    /// <summary>Returns the second factor of an account (pending or enabled), or <c>null</c>.</summary>
    Task<TwoFactorAuth?> FindAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Stages a new row.</summary>
    void Add(TwoFactorAuth twoFactor);

    /// <summary>Stages the deletion of a row.</summary>
    void Remove(TwoFactorAuth twoFactor);
}
