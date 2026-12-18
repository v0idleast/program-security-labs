namespace StudyForge.Application.Auth;

/// <summary>
/// Security events that are not in the audit log, because they belong to no account or are no action of a user. They go to the server log.
/// </summary>
public interface ISecurityEvents
{
    /// <summary>Somebody tried to sign in with an email that has no account. The email is not noted: people type passwords there.</summary>
    void SignInWithUnknownEmail();

    /// <summary>A refresh token was used again after its exchange, which means it was copied. All sessions of the account were ended.</summary>
    void RefreshTokenReused(Guid userId);
}
