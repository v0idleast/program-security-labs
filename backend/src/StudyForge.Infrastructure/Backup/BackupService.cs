using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using StudyForge.Application.Abstractions;
using StudyForge.Infrastructure.Encryption;
using StudyForge.Infrastructure.Storage;

namespace StudyForge.Infrastructure.Backup;

/// <summary>
/// Makes and restores encrypted backups: one file with the database and all uploaded files. The server may go on running while one is made.
/// </summary>
/// <remarks>
/// A ZIP archive with the entries <c>manifest</c>, <c>database</c> and <c>uploads/…</c>. The first two are encrypted with the backup key; the uploaded
/// files are taken as they lie on the disk, already encrypted. The key file is not part of it.
/// </remarks>
public sealed class BackupService(LocalFileStorage files, DataCipher cipher, IClock clock)
{
    /// <summary>File extension of backups.</summary>
    public const string Extension = ".sfbackup";

    private const string ManifestEntry = "manifest";
    private const string DatabaseEntry = "database";
    private const string UploadsPrefix = "uploads/";

    /// <summary>Makes a backup.</summary>
    /// <param name="connectionString">Connection string of the database.</param>
    /// <param name="folder">Folder for the new file (created when missing).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Path of the backup and its table of contents.</returns>
    /// <exception cref="InvalidOperationException">There is no database, or an uploaded file is not encrypted.</exception>
    public async Task<(string Path, BackupManifest Manifest)> CreateAsync(string connectionString, string folder, CancellationToken cancellationToken)
    {
        var database = DatabasePath(connectionString);
        if (!File.Exists(database))
        {
            throw new InvalidOperationException($"There is no database '{database}'.");
        }

        Directory.CreateDirectory(folder);
        var now = clock.UtcNow;
        var path = Path.Combine(Path.GetFullPath(folder), BackupFolder.NameFor(now));
        var copy = $"{database}.{Guid.NewGuid():N}.tmp"; // beside the database, which is no better protected
        try
        {
            var version = CopyDatabase(database, copy);
            var id = Guid.NewGuid();
            var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
            await using (var output = new FileStream(path + ".tmp", FileMode.CreateNew, FileAccess.Write))
            await using (var archive = new ZipArchive(output, ZipArchiveMode.Create))
            {
                await AddAsync(archive, DatabaseEntry, cipher.Seal(EncryptionPurpose.Backup, Context(id, DatabaseEntry), await File.ReadAllBytesAsync(copy, cancellationToken)), cancellationToken);
                foreach (var key in files.ListKeys())
                {
                    byte[] data;
                    try
                    {
                        data = await files.ReadAllAsync(key, cancellationToken);
                    }
                    catch (FileNotFoundException)
                    {
                        continue; // deleted by its owner a moment ago
                    }

                    if (!DataCipher.IsSealed(data))
                    {
                        throw new InvalidOperationException("Some uploaded files are not encrypted yet. Run the server once with --encrypt-uploads first.");
                    }

                    hashes[key] = Convert.ToHexStringLower(SHA256.HashData(data));
                    await AddAsync(archive, UploadsPrefix + key, data, cancellationToken);
                }

                var manifest = new BackupManifest(id, now, version, hashes);
                await AddAsync(archive, ManifestEntry, cipher.Seal(EncryptionPurpose.Backup, ManifestEntry, JsonSerializer.SerializeToUtf8Bytes(manifest)), cancellationToken);
            }

            File.Move(path + ".tmp", path);
            return (path, await VerifyAsync(path, cancellationToken)); // a backup that cannot be read back is not one
        }
        finally
        {
            File.Delete(copy);
            File.Delete(path + ".tmp");
        }
    }

    /// <summary>Checks a backup completely without writing anything.</summary>
    /// <exception cref="DecryptionException">It was changed, is incomplete, or its key is missing.</exception>
    public async Task<BackupManifest> VerifyAsync(string path, CancellationToken cancellationToken) => (await ReadAsync(path, null, cancellationToken)).Manifest;

    /// <summary>Restores a backup into an empty place. Everything is checked before the first byte is written.</summary>
    /// <param name="path">The backup.</param>
    /// <param name="connectionString">Connection string of the database to create.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="InvalidOperationException">There is a database or an uploaded file already.</exception>
    /// <exception cref="DecryptionException">The backup was changed, is incomplete, or its key is missing.</exception>
    public async Task<BackupManifest> RestoreAsync(string path, string connectionString, CancellationToken cancellationToken)
    {
        var database = DatabasePath(connectionString);
        if (File.Exists(database) || File.Exists(database + "-wal") || files.ListKeys().Any())
        {
            throw new InvalidOperationException($"There are data already. Move '{database}' (with its -wal and -shm files) and the folder '{files.RootPath}' away first.");
        }

        await VerifyAsync(path, cancellationToken);
        var (manifest, content) = await ReadAsync(path, files, cancellationToken);
        Directory.CreateDirectory(Path.GetDirectoryName(database)!);
        await File.WriteAllBytesAsync(database + ".restoring", content, cancellationToken);
        EndSessions(database + ".restoring");
        File.Move(database + ".restoring", database); // last, so that a database means a complete restore
        return manifest;
    }

    /// <summary>Otherwise sessions would come back that were signed out, or stolen and ended, after the backup was made.</summary>
    private static void EndSessions(string database)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'RefreshTokens'";
        if (command.ExecuteScalar() is not null)
        {
            command.CommandText = "DELETE FROM RefreshTokens";
            command.ExecuteNonQuery();
        }
    }

    private static string DatabasePath(string connectionString) => Path.GetFullPath(new SqliteConnectionStringBuilder(connectionString).DataSource);

    private static string Context(Guid id, string entry) => $"{id:N}/{entry}";

    /// <summary>Copies the database as it is at one moment, including its journal, and returns its version.</summary>
    private static string CopyDatabase(string from, string to)
    {
        using var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = from, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString());
        using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = to, Pooling = false }.ToString());
        source.Open();
        target.Open();
        source.BackupDatabase(target);
        using var command = target.CreateCommand();
        command.CommandText = "PRAGMA quick_check";
        if (command.ExecuteScalar() as string != "ok")
        {
            throw new InvalidOperationException("The database is damaged; no backup was made.");
        }

        command.CommandText = "SELECT max(MigrationId) FROM __EFMigrationsHistory";
        return command.ExecuteScalar() as string ?? string.Empty;
    }

    private static async Task AddAsync(ZipArchive archive, string name, byte[] data, CancellationToken cancellationToken)
    {
        await using var entry = await archive.CreateEntry(name, CompressionLevel.NoCompression).OpenAsync(cancellationToken);
        await entry.WriteAsync(data, cancellationToken);
    }

    /// <summary>Checks every part; writes uploaded files to <paramref name="target"/> when given.</summary>
    private async Task<(BackupManifest Manifest, byte[] Database)> ReadAsync(string path, LocalFileStorage? target, CancellationToken cancellationToken)
    {
        try
        {
            await using var archive = await ZipFile.OpenReadAsync(path, cancellationToken);
            var manifest = JsonSerializer.Deserialize<BackupManifest>(
                cipher.Open(EncryptionPurpose.Backup, ManifestEntry, await ReadEntryAsync(archive, ManifestEntry, cancellationToken)))!;
            var database = cipher.Open(EncryptionPurpose.Backup, Context(manifest.Id, DatabaseEntry), await ReadEntryAsync(archive, DatabaseEntry, cancellationToken));
            foreach (var (key, hash) in manifest.Files)
            {
                var data = await ReadEntryAsync(archive, UploadsPrefix + key, cancellationToken);
                if (Convert.ToHexStringLower(SHA256.HashData(data)) != hash)
                {
                    throw new DecryptionException($"The file '{key}' in the backup was changed.");
                }

                if (target is not null)
                {
                    await target.SaveAsync(key, new MemoryStream(data), cancellationToken);
                }
            }

            return (manifest, database);
        }
        catch (InvalidDataException ex)
        {
            throw new DecryptionException("The file is damaged or not a backup of StudyForge.", ex);
        }
    }

    private static async Task<byte[]> ReadEntryAsync(ZipArchive archive, string name, CancellationToken cancellationToken)
    {
        var entry = archive.GetEntry(name) ?? throw new DecryptionException($"The backup is incomplete: '{name}' is missing.");
        await using var stream = await entry.OpenAsync(cancellationToken);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }
}
