using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Infrastructure.Tests.Persistence;

/// <summary>Starting the application with databases of earlier versions, interrupted updates and foreign files.</summary>
public sealed class MigrationTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("studyforge-migration-").FullName;

    private string Database => Path.Combine(_folder, "studyforge.db");

    private string Marker => Database + ".migrating";

    private string[] Backups => Directory.GetFiles(_folder, "studyforge-backup-*.db");

    private static readonly IReadOnlyList<string> Versions = AllVersions();

    private static string PreviousVersion => Versions[^2];

    /// <summary>Version before quiz tables were rebuilt, the change that can fail half-way.</summary>
    private const string BeforeQuizResults = "20261208185250_AddAuditLog";

    public static TheoryData<string> EarlierVersions() => new(Versions.SkipLast(1));

    private static IReadOnlyList<string> AllVersions()
    {
        using var db = new StudyForgeDbContext(new DbContextOptionsBuilder<StudyForgeDbContext>().UseSqlite("Data Source=:memory:").Options);
        return [.. db.Database.GetMigrations()];
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    private ServiceProvider Services() => new ServiceCollection()
        .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
        .AddDbContext<StudyForgeDbContext>(o => o.UseSqlite($"Data Source={Database}"))
        .BuildServiceProvider();

    /// <summary>What the application does with the database when it starts.</summary>
    private async Task StartAsync()
    {
        await using var services = Services();
        await services.MigrateDatabaseAsync();
    }

    private async Task CreateAsync(string version)
    {
        await using var services = Services();
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>().GetService<IMigrator>().MigrateAsync(version);
    }

    private object? Scalar(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private long Count(string table, string where = "1") => (long)Scalar($"SELECT count(*) FROM \"{table}\" WHERE {where}")!;

    private bool HasTable(string name) => Count("sqlite_master", $"type = 'table' AND name = '{name}'") == 1;

    /// <summary>Inserts a row if the version has the table; columns that must not be empty and are not given get 0 or an empty text.</summary>
    private void Insert(string table, params (string Column, object Value)[] values)
    {
        if (!HasTable(table))
        {
            return;
        }

        using var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        connection.Open();
        var columns = new List<(string Name, string Type, bool Required)>();
        using (var info = connection.CreateCommand())
        {
            info.CommandText = $"SELECT name, type, \"notnull\" FROM pragma_table_info('{table}')";
            using var reader = info.ExecuteReader();
            while (reader.Read())
            {
                columns.Add((reader.GetString(0), reader.GetString(1), reader.GetBoolean(2)));
            }
        }

        var given = values.Where(v => columns.Exists(c => c.Name == v.Column)).ToDictionary(v => v.Column, v => v.Value);
        foreach (var (name, type, _) in columns.Where(c => c.Required && !given.ContainsKey(c.Name)))
        {
            given[name] = type == "TEXT" ? (name.EndsWith("At", StringComparison.Ordinal) ? "2026-12-01 10:00:00+00:00" : "x") : 0;
        }

        using var command = connection.CreateCommand();
        command.CommandText = $"INSERT INTO \"{table}\" ({string.Join(", ", given.Keys.Select(k => $"\"{k}\""))}) VALUES ({string.Join(", ", given.Keys.Select(k => $"${k}"))})";
        foreach (var (name, value) in given)
        {
            command.Parameters.AddWithValue("$" + name, value);
        }

        command.ExecuteNonQuery();
    }

    /// <summary>A student with a reviewed card and a graded quiz, as far as the version knows these things.</summary>
    private void Fill()
    {
        Insert("AspNetUsers", ("Id", "U"), ("Email", "student@uni.test"), ("NormalizedUserName", "STUDENT"));
        Insert("Decks", ("Id", "D"), ("OwnerId", "U"), ("Title", "Biology"), ("Tags", "[]"));
        Insert("Documents", ("Id", "O"), ("DeckId", "D"));
        Insert("Chunks", ("Id", "K"), ("DocumentId", "O"));
        Insert("Cards", ("Id", "C"), ("DeckId", "D"), ("Kind", "Basic"), ("Question", "Osmosis?"), ("Answer", "Diffusion"));
        Insert("ReviewStates", ("Id", "S"), ("CardId", "C"));
        Insert("ReviewLogs", ("Id", "L1"), ("CardId", "C"), ("DeckId", "D"), ("UserId", "U"), ("Grade", 4));
        Insert("ReviewLogs", ("Id", "L2"), ("CardId", "C"), ("DeckId", "D"), ("UserId", "U"), ("Grade", 1));
        Insert("GenerationJobs", ("Id", "J"), ("UserId", "U"), ("DocumentId", "O"));
        Insert("Quizzes", ("Id", "Q"), ("DeckId", "D"), ("UserId", "U"), ("Status", "Graded"), ("Score", 1), ("QuestionCount", 1));
        Insert("QuizQuestions", ("Id", "X"), ("QuizId", "Q"), ("CardId", "C"), ("Kind", "Basic"), ("Prompt", "Osmosis?"), ("Order", 1));
        Insert("StudyGroups", ("Id", "G"), ("OwnerId", "U"), ("JoinCode", "ABC"));
        Insert("GroupMembers", ("Id", "M"), ("GroupId", "G"), ("UserId", "U"));
        Insert("SharedDecks", ("Id", "H"), ("GroupId", "G"), ("DeckId", "D"), ("OwnerId", "U"));
    }

    private static readonly string[] Tables =
    [
        "AspNetUsers", "Decks", "Documents", "Chunks", "Cards", "ReviewStates", "ReviewLogs", "GenerationJobs", "Quizzes", "QuizQuestions",
        "StudyGroups", "GroupMembers", "SharedDecks",
    ];

    private Dictionary<string, long> Rows() => Tables.Where(HasTable).ToDictionary(t => t, t => Count(t));

    private void ShouldBeUpToDateAndConsistent()
    {
        using var db = new StudyForgeDbContext(new DbContextOptionsBuilder<StudyForgeDbContext>().UseSqlite($"Data Source={Database};Pooling=False").Options);
        db.Database.GetPendingMigrations().Should().BeEmpty();
        db.Database.HasPendingModelChanges().Should().BeFalse();
        Scalar("PRAGMA integrity_check").Should().Be("ok");
        Count("pragma_foreign_key_check").Should().Be(0);
        Scalar("PRAGMA journal_mode").Should().Be("wal");
        File.Exists(Marker).Should().BeFalse();
    }

    [Fact]
    public async Task AFreshDatabase_IsCreatedWithoutABackup()
    {
        await StartAsync();

        ShouldBeUpToDateAndConsistent();
        Backups.Should().BeEmpty();
        await StartAsync();
        Backups.Should().BeEmpty("nothing had to be changed");
    }

    [Theory]
    [MemberData(nameof(EarlierVersions))]
    public async Task ADatabaseOfEveryEarlierVersion_KeepsItsData(string version)
    {
        await CreateAsync(version);
        Fill();
        var before = Rows();

        await StartAsync();

        ShouldBeUpToDateAndConsistent();
        var after = Rows();
        before.Where(t => after[t.Key] != t.Value).Should().BeEmpty("no row may get lost");
        if (before.ContainsKey("ReviewLogs"))
        {
            Count("ReviewLogs", "DeckId = 'D' AND CardId = 'C'").Should().Be(2, "older reviews get the deck of their card");
        }

        if (before.ContainsKey("Quizzes"))
        {
            Count("Quizzes", "DeckId = 'D' AND Score = 1").Should().Be(1);
        }

        var backup = Backups.Should().ContainSingle().Subject;
        backup.Should().Contain(version);
        using var copy = new SqliteConnection($"Data Source={backup};Mode=ReadOnly;Pooling=False");
        copy.Open();
        using var command = copy.CreateCommand();
        command.CommandText = "SELECT max(MigrationId) FROM __EFMigrationsHistory";
        command.ExecuteScalar().Should().Be(version);
    }

    /// <summary>The program died in the middle: tables half rebuilt, EF Core's own lock left behind.</summary>
    [Fact]
    public async Task AnInterruptedUpdate_IsUndoneAndRepeatedAtTheNextStart()
    {
        var version = PreviousVersion;
        await CreateAsync(version);
        Fill();
        var before = Rows();
        MigrationGuard.For($"Data Source={Database}", NullLogger.Instance)!.Begin(version);
        Scalar("""
            PRAGMA foreign_keys = 0;
            INSERT INTO __EFMigrationsLock (Id, Timestamp) VALUES (1, '2026-12-14');
            CREATE TABLE ef_temp_Quizzes (Id TEXT);
            DROP TABLE Quizzes;
            """);

        await StartAsync().WaitAsync(TimeSpan.FromSeconds(30));

        ShouldBeUpToDateAndConsistent();
        Rows().Should().BeEquivalentTo(before);
        HasTable("ef_temp_Quizzes").Should().BeFalse();
    }

    [Fact]
    public async Task ALockLeftByADeadProcess_DoesNotStopTheStart()
    {
        await StartAsync();
        Scalar("INSERT INTO __EFMigrationsLock (Id, Timestamp) VALUES (1, '2026-12-14')");

        await StartAsync().WaitAsync(TimeSpan.FromSeconds(30));

        ShouldBeUpToDateAndConsistent();
    }

    [Fact]
    public async Task AFailingUpdate_ChangesNothing_AndSaysSo()
    {
        const string version = BeforeQuizResults;
        await CreateAsync(version);
        Fill();
        Scalar("CREATE TABLE ef_temp_Quizzes (Id TEXT); CREATE TABLE \"ef_temp_Cards\" (Id TEXT); ALTER TABLE Cards ADD COLUMN IsImported INTEGER");
        var before = Rows();

        var error = (await FluentActions.Invoking(StartAsync).Should().ThrowAsync<InvalidOperationException>()).Which;

        error.Message.Should().Contain("Nothing was changed").And.Contain(Path.GetFileName(Backups.Single()));
        Rows().Should().BeEquivalentTo(before);
        Scalar("SELECT max(MigrationId) FROM __EFMigrationsHistory").Should().Be(version);
        File.Exists(Marker).Should().BeFalse();
    }

    [Fact]
    public async Task ADatabaseOfANewerVersion_IsRefusedUntouched()
    {
        await StartAsync();
        Scalar("INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ('29991231235959_FromTheFuture', '99')");

        (await FluentActions.Invoking(StartAsync).Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("newer version");

        Backups.Should().BeEmpty();
    }

    [Fact]
    public async Task AMissingCopy_StopsTheStart_InsteadOfUsingAHalfChangedDatabase()
    {
        await StartAsync();
        await File.WriteAllTextAsync(Marker, "studyforge-backup-gone.db");

        (await FluentActions.Invoking(StartAsync).Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("is missing");
    }

    [Fact]
    public async Task TwoServersStartingAtOnce_CannotChangeTheSameDatabase()
    {
        using var other = MigrationGuard.For($"Data Source={Database}", NullLogger.Instance)!.LockOut();

        (await FluentActions.Invoking(StartAsync).Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("Another StudyForge server");
    }

    /// <summary>Going back behind the change of quiz results and forward again keeps everything the older schema can hold.</summary>
    [Fact]
    public async Task AChangeThatRemovesColumns_CanBeUndone()
    {
        await StartAsync();
        Fill();
        Insert("Quizzes", ("Id", "Q2"), ("UserId", "U"), ("Status", "Graded"), ("QuestionCount", 1));

        await CreateAsync(BeforeQuizResults);

        Count("Quizzes").Should().Be(1, "the older schema has no place for results of deleted decks");
        Count("QuizQuestions").Should().Be(1);
        await StartAsync();
        ShouldBeUpToDateAndConsistent();
    }
}
