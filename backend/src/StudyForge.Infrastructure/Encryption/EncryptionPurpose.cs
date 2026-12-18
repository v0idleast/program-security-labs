namespace StudyForge.Infrastructure.Encryption;

/// <summary>What something is encrypted for. Every purpose has a key of its own, derived from the master key.</summary>
public enum EncryptionPurpose
{
    /// <summary>Uploaded files.</summary>
    Upload,

    /// <summary>Secrets of authenticator apps.</summary>
    TwoFactor,

    /// <summary>Backups.</summary>
    Backup,
}
