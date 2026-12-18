namespace StudyForge.Infrastructure.Encryption;

/// <summary>Settings of encryption; bound from the <c>Encryption</c> configuration section.</summary>
public sealed class EncryptionOptions
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "Encryption";

    /// <summary>File with the master keys. Empty means <c>.studyforge/master.key</c> in the home folder of the computer account.</summary>
    public string? KeyFile { get; set; }

    /// <summary>Absolute path of the key file.</summary>
    public string KeyFilePath => Path.GetFullPath(string.IsNullOrWhiteSpace(KeyFile)
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".studyforge", "master.key")
        : KeyFile);
}
