using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace StudyForge.Infrastructure.Persistence;

/// <summary>Brings the database schema up to date at application start, without ever leaving a half-changed database behind.</summary>
public static class DatabaseInitializer
{
    /// <summary>
    /// Applies pending EF Core migrations. A missing database file is created, so a fresh checkout runs without any manual step.
    /// </summary>
    /// <remarks>
    /// SQLite cannot rebuild a table inside one transaction, so a crash in the middle could damage an existing database. Before it is changed
    /// it is therefore copied (<see cref="MigrationGuard"/>); the copy comes back when a migration fails or was interrupted.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The database could not be updated; it is as it was before.</exception>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));
        var guard = MigrationGuard.For(db.Database.GetConnectionString(), logger);

        using var exclusive = guard?.LockOut();
        guard?.CloseToOthers();
        guard?.RestoreInterrupted();
        guard?.RemoveAbandonedLock();
        var applied = guard is { HasDatabase: true } ? (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).ToList() : [];
        var known = db.Database.GetMigrations().ToHashSet();
        if (applied.Find(m => !known.Contains(m)) is { } unknown)
        {
            throw new InvalidOperationException(
                $"The database was made by a newer version of StudyForge (it has the change '{unknown}'). Start that version, or restore an older backup.");
        }

        if (applied.Count > 0 && applied.Count < known.Count)
        {
            await MigrateExistingAsync(db, guard!, applied[^1], cancellationToken);
        }
        else
        {
            await db.Database.MigrateAsync(cancellationToken);
        }

        // EF Core turns this on only for a database file it creates itself. Without it reading can make a commit fail ("database is locked").
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode = 'wal'", cancellationToken);
    }

    private static async Task MigrateExistingAsync(StudyForgeDbContext db, MigrationGuard guard, string version, CancellationToken cancellationToken)
    {
        var backup = guard.Begin(version);
        try
        {
            await db.Database.MigrateAsync(cancellationToken);
            await EnsureConsistentAsync(db, cancellationToken);
        }
        catch (Exception ex)
        {
            await db.Database.CloseConnectionAsync();
            guard.RestoreInterrupted();
            throw new InvalidOperationException(
                $"Updating the database failed. Nothing was changed: it has been restored from the copy made before ('{backup}').", ex);
        }

        guard.Complete();
    }

    /// <summary>Table rebuilds run with foreign keys switched off, so they are checked afterwards.</summary>
    private static async Task EnsureConsistentAsync(StudyForgeDbContext db, CancellationToken cancellationToken)
    {
        var connection = (SqliteConnection)db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(cancellationToken);
        foreach (var check in new[] { "PRAGMA foreign_key_check", "SELECT 1 FROM pragma_quick_check WHERE quick_check <> 'ok'" })
        {
            await using var command = connection.CreateCommand();
            command.CommandText = check;
            if (await command.ExecuteScalarAsync(cancellationToken) is not null)
            {
                throw new InvalidDataException($"The updated database is not consistent ({check}).");
            }
        }

        await db.Database.CloseConnectionAsync();
    }
}
