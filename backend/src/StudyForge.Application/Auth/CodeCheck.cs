namespace StudyForge.Application.Auth;

/// <summary>Outcome of checking a code of the second factor.</summary>
public enum CodeCheck
{
    /// <summary>Right code from the app.</summary>
    OneTimeCode,

    /// <summary>Right recovery code, now used up.</summary>
    RecoveryCode,

    /// <summary>Wrong, old or already used.</summary>
    Wrong,

    /// <summary>Too many recent failures of password or code.</summary>
    LockedOut,
}
