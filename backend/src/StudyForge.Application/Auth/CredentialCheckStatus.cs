namespace StudyForge.Application.Auth;

/// <summary>Outcome of checking an email/password pair.</summary>
public enum CredentialCheckStatus
{
    /// <summary>The password matches.</summary>
    Succeeded,

    /// <summary>Unknown email or wrong password.</summary>
    InvalidCredentials,

    /// <summary>Too many recent failures; the account is temporarily locked.</summary>
    LockedOut,
}
