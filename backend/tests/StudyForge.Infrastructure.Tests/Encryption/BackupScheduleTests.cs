using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using StudyForge.Application.Abstractions;
using StudyForge.Infrastructure.Backup;
using StudyForge.Infrastructure.Encryption;
using StudyForge.Infrastructure.Storage;

namespace StudyForge.Infrastructure.Tests.Encryption;

public sealed class BackupScheduleTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("studyforge-schedule-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void TheNewestAndOnePerWeek_AreKept()
    {
        var start = new DateTimeOffset(2026, 12, 18, 2, 0, 0, TimeSpan.Zero); // a Friday
        var daily = Enumerable.Range(0, 60).Select(i => ($"b{i}", start.AddDays(-i))).ToList();

        var kept = daily.Select(b => b.Item1).Except(BackupFolder.Outdated(daily, 7, 4)).ToList();

        // Seven days back to Saturday the 12th, then the newest of that week and the Sundays of the three weeks before.
        kept.Should().Equal("b0", "b1", "b2", "b3", "b4", "b5", "b6", "b7", "b12", "b19", "b26");
    }

    [Fact]
    public void FewBackups_AreAllKept() => BackupFolder.Outdated([("a", DateTimeOffset.UnixEpoch)], 7, 4).Should().BeEmpty();

    [Fact]
    public async Task ABackupIsMadeWhenDue_AndForeignFilesAreNeverDeleted()
    {
        var clock = new TestClock { UtcNow = new DateTimeOffset(2026, 12, 1, 2, 0, 0, TimeSpan.Zero) };
        var backups = Path.Combine(_folder, "backups");
        Directory.CreateDirectory(backups);
        var foreign = Path.Combine(backups, "studyforge-my-own-copy.sfbackup");
        await File.WriteAllTextAsync(foreign, "x");
        var worker = Worker(backups, clock);

        (await worker.RunOnceAsync(default)).Should().BeTrue("there is none yet");
        (await worker.RunOnceAsync(default)).Should().BeFalse("the newest one is fresh");
        for (var day = 0; day < 20; day++)
        {
            clock.UtcNow += TimeSpan.FromHours(24);
            (await worker.RunOnceAsync(default)).Should().BeTrue();
        }

        BackupFolder.List(backups).Should().HaveCountLessThanOrEqualTo(2 + 1).And.Contain(b => b.MadeAt == clock.UtcNow);
        File.Exists(foreign).Should().BeTrue();
    }

    private BackupWorker Worker(string backups, IClock clock)
    {
        var database = Path.Combine(_folder, "studyforge.db");
        using (var connection = new SqliteConnection($"Data Source={database};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE __EFMigrationsHistory (MigrationId TEXT); CREATE TABLE RefreshTokens (Id TEXT); INSERT INTO RefreshTokens VALUES ('old session')";
            command.ExecuteNonQuery();
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection([new("ConnectionStrings:Default", $"Data Source={database}")]).Build();
        var service = Service(clock, "uploads");
        return new BackupWorker(service, new BackupOptions { Folder = backups, KeepNewest = 2, KeepWeeks = 1 }, configuration, clock, NullLogger<BackupWorker>.Instance);
    }

    private BackupService Service(IClock clock, string uploads) => new(
        new LocalFileStorage(Path.Combine(_folder, uploads), NullLogger<LocalFileStorage>.Instance),
        new DataCipher(MasterKeyRing.Open(Path.Combine(_folder, "master.key"), mayCreate: true)),
        clock);

    [Fact]
    public async Task SessionsFromTheBackup_DoNotComeBack()
    {
        var clock = new TestClock { UtcNow = DateTimeOffset.Parse("2026-12-18T02:00:00Z", CultureInfo.InvariantCulture) };
        var backups = Path.Combine(_folder, "backups");
        await Worker(backups, clock).RunOnceAsync(default);
        var restored = Path.Combine(_folder, "restored.db");

        await Service(clock, "new-uploads").RestoreAsync(BackupFolder.List(backups)[0].Path, $"Data Source={restored}", default);

        using var connection = new SqliteConnection($"Data Source={restored};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM RefreshTokens";
        command.ExecuteScalar().Should().Be(0L);
    }

    private sealed class TestClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; }
    }
}
