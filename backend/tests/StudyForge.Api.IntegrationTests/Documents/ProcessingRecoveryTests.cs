using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;

namespace StudyForge.Api.IntegrationTests.Documents;

/// <summary>
/// Simulates a crash during processing: documents are left in "Extracting" in the database, and a new
/// API instance (a restart) on the same database and storage must finish or fail them.
/// </summary>
public sealed class ProcessingRecoveryTests : IDisposable
{
    private readonly string _database = Path.Combine(Path.GetTempPath(), $"studyforge-recovery-{Guid.NewGuid():N}.db");
    private readonly string _storage = Path.Combine(Path.GetTempPath(), $"studyforge-recovery-{Guid.NewGuid():N}");

    private string ConnectionString => $"Data Source={_database}";

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _database, _database + "-wal", _database + "-shm" })
        {
            File.Delete(file);
        }

        if (Directory.Exists(_storage))
        {
            Directory.Delete(_storage, recursive: true);
        }
    }

    [Fact]
    public async Task AfterARestart_InterruptedDocumentsAreProcessedAgain_OrFailAfterTooManyAttempts()
    {
        Guid interrupted, crashing;
        await using (var first = new StudyForgeApiFactory(ConnectionString, _storage))
        {
            var student = await StudentClient.RegisterAsync(first);
            var deckId = (await student.CreateDeckAsync()).Id;
            interrupted = (await student.UploadOkAsync(deckId, "notes.txt", Encoding.UTF8.GetBytes("# Cells\n\nCells are the units of life."))).Id;
            crashing = (await student.UploadOkAsync(deckId, "crash.txt", Encoding.UTF8.GetBytes("This file keeps crashing the worker."))).Id;
            await student.WaitUntilProcessedAsync(interrupted);
            await student.WaitUntilProcessedAsync(crashing);
        }

        // Pretend the process died while extracting both documents (the second one for the third time).
        await using (var db = new SqliteConnection(ConnectionString))
        {
            await db.OpenAsync();
            var command = db.CreateCommand();
            command.CommandText = """
                UPDATE Documents SET Status = 'Extracting', ProcessingAttempts = 1 WHERE Id = $a;
                UPDATE Documents SET Status = 'Extracting', ProcessingAttempts = 3 WHERE Id = $b;
                """;
            command.Parameters.AddWithValue("$a", interrupted.ToString().ToUpperInvariant());
            command.Parameters.AddWithValue("$b", crashing.ToString().ToUpperInvariant());
            (await command.ExecuteNonQueryAsync()).Should().Be(2);
        }

        await using var restarted = new StudyForgeApiFactory(ConnectionString, _storage);
        var recovered = await WaitForAsync(restarted, interrupted, d => d.Status == DocumentStatus.Chunked);
        recovered.Status.Should().Be(DocumentStatus.Chunked, string.Join('\n', restarted.Logs.Lines));
        recovered.ChunkCount.Should().Be(1);
        recovered.ProcessingAttempts.Should().Be(2);
        var failed = await WaitForAsync(restarted, crashing, d => d.Status == DocumentStatus.Failed);
        failed.Status.Should().Be(DocumentStatus.Failed);
        failed.ErrorMessage.Should().Be(DocumentProcessor.InterruptedMessage);
    }

    [Fact]
    public async Task ADocumentMissingFromTheQueue_IsPickedUpByTheIdleSweep_WithoutARestart()
    {
        await using var api = new StudyForgeApiFactory(ConnectionString, _storage, new Dictionary<string, string> { ["Documents:IdleSweepSeconds"] = "1" });
        var student = await StudentClient.RegisterAsync(api);
        var deckId = (await student.CreateDeckAsync()).Id;
        var id = (await student.UploadOkAsync(deckId, "notes.txt", Encoding.UTF8.GetBytes("# Cells\n\nCells are the units of life."))).Id;
        await student.WaitUntilProcessedAsync(id);

        // The row says "waiting" but nothing is in the in-memory queue (as after a failed attempt).
        await using (var db = new SqliteConnection(ConnectionString))
        {
            await db.OpenAsync();
            var command = db.CreateCommand();
            command.CommandText = "UPDATE Documents SET Status = 'Uploaded' WHERE Id = $id";
            command.Parameters.AddWithValue("$id", id.ToString().ToUpperInvariant());
            (await command.ExecuteNonQueryAsync()).Should().Be(1);
        }

        var document = await WaitForAsync(api, id, d => d.Status == DocumentStatus.Chunked && d.ProcessingAttempts == 2);
        document.Status.Should().Be(DocumentStatus.Chunked, string.Join('\n', api.Logs.Lines));
        document.ProcessingAttempts.Should().Be(2);
    }

    /// <summary>Reads the document through the application layer of the restarted instance (no user session needed).</summary>
    private static async Task<Document> WaitForAsync(StudyForgeApiFactory factory, Guid id, Func<Document, bool> done)
    {
        _ = factory.Server; // starts the host and with it the background worker
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            using var scope = factory.Services.CreateScope();
            var documents = scope.ServiceProvider.GetRequiredService<IDocumentRepository>();
            var document = (await documents.FindByIdAsync(id, default))!;
            if (done(document) || DateTime.UtcNow > deadline)
            {
                return document;
            }

            await Task.Delay(50);
        }
    }
}
