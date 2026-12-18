namespace StudyForge.Infrastructure.Backup;

/// <summary>Table of contents of a backup. It is encrypted and authenticated, so a part can be neither exchanged nor left out unnoticed.</summary>
/// <param name="Id">Random id of the backup.</param>
/// <param name="CreatedAt">When it was made (UTC).</param>
/// <param name="DatabaseVersion">Last schema change of the database.</param>
/// <param name="Files">Uploaded files: storage key → SHA-256 (hex) of the encrypted file.</param>
public sealed record BackupManifest(Guid Id, DateTimeOffset CreatedAt, string DatabaseVersion, IReadOnlyDictionary<string, string> Files);
