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

    /// <summary>Verifies a password, counting failures towards lockout.</summary>
    Task<CredentialCheckResult> CheckCredentialsAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>Finds an account by id, or returns <c>null</c>.</summary>
    Task<UserAccount?> FindByIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Returns the present session requirements of an account, or <c>null</c> if it does not exist.</summary>
    Task<UserSession?> FindSessionAsync(Guid userId, CancellationToken cancellationToken);
}
