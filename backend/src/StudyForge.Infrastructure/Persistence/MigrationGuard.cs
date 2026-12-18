using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using StudyForge.Infrastructure.Encryption;

namespace StudyForge.Infrastructure.Persistence;

/// <summary>
/// Protects a SQLite file while its schema changes. <see cref="Begin"/> copies it and leaves a marker file with the name of the copy;
/// <see cref="Complete"/> removes the marker. A marker found at the next start means that the program died in between, and
/// <see cref="RestoreInterrupted"/> puts the copy back. The server answers no requests before it is complete, so nothing can be lost.
/// </summary>
/// <remarks>Copies are never deleted by the application.</remarks>
public sealed class MigrationGuard
{
    private readonly string _database;
    private readonly ILogger _logger;

    private MigrationGuard(string database, ILogger logger)
    {
        _database = database;
        _logger = logger;
    }

    /// <summary>Whether there is a database file with something in it.</summary>
    public bool HasDatabase => new FileInfo(_database) is { Exists: true, Length: > 0 };

    private string Marker => _database + ".migrating";

    /// <summary>The guard for a connection string; <c>null</c> for in-memory databases.</summary>
    public static MigrationGuard? For(string? connectionString, ILogger logger)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        return builder.Mode == SqliteOpenMode.Memory || builder.DataSource is "" or ":memory:" || builder.DataSource.StartsWith("file:", StringComparison.Ordinal)
            ? null
            : new MigrationGuard(Path.GetFullPath(builder.DataSource), logger);
    }

    /// <summary>
    /// Keeps a second server from changing the same database at the same time, until the result is disposed. The operating system releases it
    /// when the program dies.
    /// </summary>
    /// <exception cref="InvalidOperationException">Another server is updating the database right now.</exception>
    public IDisposable LockOut()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_database)!);
        try
        {
            return new FileStream(_database + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (IOException ex)
        {
            throw new InvalidOperationException("Another StudyForge server is starting with the same database. Stop it, or wait until it is ready.", ex);
        }
    }

    /// <summary>Takes the rights of other computer accounts away from the database, its journal and its copies made by older versions.</summary>
    public void CloseToOthers()
    {
        foreach (var file in Directory.EnumerateFiles(Path.GetDirectoryName(_database)!, Path.GetFileNameWithoutExtension(_database) + "*.db*"))
        {
            FilePermissions.Tighten(file);
        }
    }

    /// <summary>
    /// Removes the lock that EF Core leaves in the database when the program dies during a migration; EF Core would wait for it for ever.
    /// Only while <see cref="LockOut"/> is held, so the lock cannot belong to a running server.
    /// </summary>
    public void RemoveAbandonedLock()
    {
        if (!HasDatabase)
        {
            return;
        }

        using var connection = Open(_database, SqliteOpenMode.ReadWrite);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsLock'";
        if (command.ExecuteScalar() is not null)
        {
            command.CommandText = "DELETE FROM \"__EFMigrationsLock\"";
            command.ExecuteNonQuery();
        }
    }

    /// <summary>Copies the database and marks it as being changed.</summary>
    /// <param name="version">Last migration it has, used in the name of the copy.</param>
    /// <returns>Path of the copy.</returns>
    public string Begin(string version)
    {
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff", CultureInfo.InvariantCulture);
        var backup = Path.Combine(
            Path.GetDirectoryName(_database)!, $"{Path.GetFileNameWithoutExtension(_database)}-backup-{stamp}-{version}.db");
        using (var source = Open(_database, SqliteOpenMode.ReadWrite))
        using (var target = Open(backup, SqliteOpenMode.ReadWriteCreate))
        {
            source.BackupDatabase(target); // includes what is still in the write-ahead log, which copying the file would miss
        }

        using (var marker = new FileStream(Marker + ".new", FileMode.Create, FileAccess.Write))
        {
            marker.Write(Encoding.UTF8.GetBytes(Path.GetFileName(backup)));
            marker.Flush(flushToDisk: true);
        }

        File.Move(Marker + ".new", Marker, overwrite: true); // a marker is always complete

        _logger.LogInformation("Updating the database. A copy was saved as {Backup}", backup);
        return backup;
    }

    /// <summary>The change is complete.</summary>
    public void Complete() => File.Delete(Marker);

    /// <summary>Puts the copy back if a change was started and never completed.</summary>
    /// <exception cref="InvalidOperationException">The copy is missing.</exception>
    public void RestoreInterrupted()
    {
        if (!File.Exists(Marker))
        {
            return;
        }

        var backup = Path.Combine(Path.GetDirectoryName(_database)!, Path.GetFileName(File.ReadAllText(Marker).Trim()));
        if (!File.Exists(backup))
        {
            throw new InvalidOperationException(
                $"Updating the database was interrupted, and the copy made before ('{backup}') is missing. Put a backup in place of '{_database}' and delete '{Marker}'.");
        }

        SqliteConnection.ClearAllPools();
        var restored = _database + ".restoring";
        File.Copy(backup, restored, overwrite: true);
        File.Delete(_database + "-wal"); // belong to the half-changed file
        File.Delete(_database + "-shm");
        File.Move(restored, _database, overwrite: true);
        File.Delete(Marker);
        _logger.LogWarning("Updating the database had not finished. It was restored from {Backup}", backup);
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }
}
