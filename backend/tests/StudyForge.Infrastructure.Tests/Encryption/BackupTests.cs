using System.IO.Compression;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using StudyForge.Infrastructure.Backup;
using StudyForge.Infrastructure.Encryption;
using StudyForge.Infrastructure.Storage;
using StudyForge.Infrastructure.Time;

namespace StudyForge.Infrastructure.Tests.Encryption;

public sealed class BackupTests : IDisposable
{
    private const string Text = "a private lecture about osmosis";

    private readonly string _folder = Directory.CreateTempSubdirectory("studyforge-backup-").FullName;
    private readonly DataCipher _cipher;

    public BackupTests() => _cipher = new DataCipher(MasterKeyRing.Open(Path.Combine(_folder, "master.key"), mayCreate: true));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task ABackup_ComesBackComplete_AndShowsNothing()
    {
        var path = await BackupAsync("from");

        var bytes = await File.ReadAllBytesAsync(path);
        bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(Text)).Should().Be(-1);
        bytes.AsSpan().IndexOf("SQLite format"u8).Should().Be(-1);
        Directory.GetFiles(Path.Combine(_folder, "from"), "*.tmp").Should().BeEmpty();

        var target = Service("to", out var storage);
        var manifest = await target.RestoreAsync(path, Connection("to"), default);

        manifest.Files.Should().HaveCount(2);
        manifest.DatabaseVersion.Should().Be("20261218_Test");
        Scalar("to", "SELECT Text FROM Cards").Should().Be(Text);
        await using var stream = await storage.OpenReadAsync("o/one.txt", default);
        using var reader = new StreamReader(stream);
        (await reader.ReadToEndAsync()).Should().Be(Text);
    }

    [Fact]
    public async Task AChangedOrIncompleteBackup_IsRefused_AndNothingIsWritten()
    {
        var original = await BackupAsync("from");
        var other = await BackupAsync("other");
        byte[] foreign;
        using (var archive = ZipFile.OpenRead(other))
        {
            using var copy = new MemoryStream();
            using var entry = archive.GetEntry("database")!.Open();
            entry.CopyTo(copy);
            foreign = copy.ToArray();
        }

        var changes = new Dictionary<string, Action<ZipArchive>>
        {
            ["database of another backup"] = a => Replace(a, "database", foreign),
            ["missing database"] = a => a.GetEntry("database")!.Delete(),
            ["missing file"] = a => a.GetEntry("uploads/o/one.txt")!.Delete(),
            ["exchanged file"] = a => Replace(a, "uploads/o/one.txt", _cipher.Seal(EncryptionPurpose.Upload, "o/one.txt", [1])),
            ["missing manifest"] = a => a.GetEntry("manifest")!.Delete(),
        };
        foreach (var (what, change) in changes)
        {
            var path = Path.Combine(_folder, "changed.sfbackup");
            File.Copy(original, path, overwrite: true);
            using (var archive = ZipFile.Open(path, ZipArchiveMode.Update))
            {
                change(archive);
            }

            var target = Service("to", out _);
            await FluentActions.Invoking(() => target.RestoreAsync(path, Connection("to"), default)).Should().ThrowAsync<DecryptionException>(what);
            File.Exists(Database("to")).Should().BeFalse(what);
            Directory.GetFiles(Path.Combine(_folder, "to"), "*", SearchOption.AllDirectories).Should().BeEmpty(what);
        }
    }

    [Fact]
    public async Task ABackup_CannotBeReadWithAnotherKeyFile()
    {
        var path = await BackupAsync("from");
        var stranger = new DataCipher(MasterKeyRing.Open(Path.Combine(_folder, "other.key"), mayCreate: true));
        var service = new BackupService(new LocalFileStorage(Path.Combine(_folder, "x"), NullLogger<LocalFileStorage>.Instance), stranger, new SystemClock());

        await FluentActions.Invoking(() => service.VerifyAsync(path, default)).Should().ThrowAsync<DecryptionException>();
    }

    [Fact]
    public async Task ExistingData_AreNeverOverwritten()
    {
        var path = await BackupAsync("from");

        await FluentActions.Invoking(() => Service("from", out _).RestoreAsync(path, Connection("from"), default))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*data already*");
    }

    [Fact]
    public async Task FilesInClear_StopTheBackup()
    {
        Fill("from");
        var files = new LocalFileStorage(Path.Combine(_folder, "from", "uploads"), NullLogger<LocalFileStorage>.Instance);
        await files.SaveAsync("o/clear.txt", new MemoryStream([1]), default);

        await FluentActions.Invoking(() => Service("from", out _).CreateAsync(Connection("from"), Path.Combine(_folder, "backups"), default))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*--encrypt-uploads*");
        Directory.GetFiles(Path.Combine(_folder, "backups")).Should().BeEmpty();
    }

    private static void Replace(ZipArchive archive, string name, byte[] data)
    {
        archive.GetEntry(name)!.Delete();
        using var stream = archive.CreateEntry(name).Open();
        stream.Write(data);
    }

    private string Database(string name) => Path.Combine(_folder, name, "studyforge.db");

    private string Connection(string name) => $"Data Source={Database(name)}";

    private BackupService Service(string name, out EncryptedFileStorage storage)
    {
        var files = new LocalFileStorage(Path.Combine(_folder, name, "uploads"), NullLogger<LocalFileStorage>.Instance);
        storage = new EncryptedFileStorage(files, _cipher, NullLogger<EncryptedFileStorage>.Instance);
        return new BackupService(files, _cipher, new SystemClock());
    }

    private async Task<string> BackupAsync(string name)
    {
        Fill(name);
        var service = Service(name, out var storage);
        await storage.SaveAsync("o/one.txt", new MemoryStream(Encoding.UTF8.GetBytes(Text)), default);
        await storage.SaveAsync("o/two.txt", new MemoryStream([1, 2]), default);

        // A connection stays open with changes that are only in the journal yet, as with a running server.
        using var server = new SqliteConnection(Connection(name));
        server.Open();
        Run(server, $"PRAGMA journal_mode = 'wal'; INSERT INTO Cards VALUES ('{Text}')");
        return (await service.CreateAsync(Connection(name), Path.Combine(_folder, "backups"), default)).Path;
    }

    private void Fill(string name)
    {
        Directory.CreateDirectory(Path.Combine(_folder, name));
        using var connection = new SqliteConnection(Connection(name) + ";Pooling=False");
        connection.Open();
        Run(connection, "CREATE TABLE Cards (Text TEXT); CREATE TABLE __EFMigrationsHistory (MigrationId TEXT); INSERT INTO __EFMigrationsHistory VALUES ('20261218_Test')");
    }

    private object? Scalar(string name, string sql)
    {
        using var connection = new SqliteConnection(Connection(name) + ";Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static void Run(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
