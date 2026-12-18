namespace StudyForge.Application.Auth;

/// <summary>
/// Port to the identity store (implemented with ASP.NET Core Identity). It owns password hashing,
/// the password policy and lockout; the application never sees password hashes.
/// </summary>
public interface IUserAccountStore
{
    /// <summary>Creates an account with the given role.</summary>
    /// <exception cref="Exceptions.ConflictException">The email is already registered.</exception>
    /// <exception cref="Exceptions.RequestValidationException">The password breaks the password policy.</exception>
    Task<UserAccount> CreateAsync(string email, string password, string displayName, string role, CancellationToken cancellationToken);

    /// <summary>
    /// Verifies a password, counting failures towards lockout. A right password clears the count only when no second factor follows;
    /// otherwise somebody who knows the password could clear it again and again while trying codes.
    /// </summary>
    Task<CredentialCheckResult> CheckCredentialsAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>Finds an account by id, or returns <c>null</c>.</summary>
    Task<UserAccount?> FindByIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Returns the present session requirements of an account, or <c>null</c> if it does not exist.</summary>
    Task<UserSession?> FindSessionAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Verifies the password of a signed-in user, counting failures towards lockout.</summary>
    Task<CredentialCheckStatus> CheckPasswordAsync(Guid userId, string password, CancellationToken cancellationToken);

    /// <summary>Whether the account is locked because of recent failures.</summary>
    Task<bool> IsLockedOutAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Counts a wrong code and tells whether the account is locked now.</summary>
    Task<bool> CountFailureAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Clears the count after a completed sign-in.</summary>
    Task ResetFailuresAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Stages a new password. Saved by the caller.</summary>
    /// <exception cref="Exceptions.RequestValidationException">The password breaks the password policy (field <c>newPassword</c>).</exception>
    Task SetPasswordAsync(Guid userId, string password, CancellationToken cancellationToken);

    /// <summary>Stages a new session stamp, which ends all access tokens, and returns the account with it. Saved by the caller.</summary>
    Task<UserAccount> RenewSessionStampAsync(Guid userId, CancellationToken cancellationToken);
}
