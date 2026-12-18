using System.Text;
using Microsoft.Data.Sqlite;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Documents;
using StudyForge.Api.IntegrationTests.Generation;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Documents;
using StudyForge.Application.Generation;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Api.IntegrationTests.Reliability;

/// <summary>The background workers when the database cannot be written for a while, and when the in-memory queue forgets a job.</summary>
public sealed class WorkerTroubleTests : IDisposable
{
    private readonly string _database = Path.Combine(Path.GetTempPath(), $"studyforge-worker-{Guid.NewGuid():N}.db");
    private readonly FakeOllama _ollama = new();
    private readonly StudyForgeApiFactory _api;

    public WorkerTroubleTests()
    {
        _api = new StudyForgeApiFactory(
            $"Data Source={_database};Default Timeout=1", // a locked database is an error after one second, not after thirty
            null,
            new Dictionary<string, string> { ["Documents:IdleSweepSeconds"] = "1", ["Ai:IdleSweepSeconds"] = "1" })
        {
            OllamaHandler = _ollama,
        };
    }

    public void Dispose()
    {
        _api.Dispose();
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _database, _database + "-wal", _database + "-shm" })
        {
            File.Delete(file);
        }
    }

    private static async Task<T> EventuallyAsync<T>(Func<Task<T>> read, Func<T, bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var value = await read();
            if (done(value) || DateTime.UtcNow > deadline)
            {
                return value;
            }

            await Task.Delay(100);
        }
    }

    private async Task<int> ExecuteAsync(string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={_database};Pooling=False");
        await connection.OpenAsync();
        var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteNonQueryAsync();
    }

    /// <summary>Another program holds the write lock, e.g. a backup tool, while a step of the job wants to save its cards.</summary>
    [Fact]
    public async Task ADatabaseLockedForAWhile_DelaysTheWork_ButLosesAndRepeatsNothing()
    {
        var student = await StudentClient.RegisterAsync(_api);
        var deck = await student.CreateDeckAsync();
        var document = await student.UploadOkAsync(deck.Id, "lecture.md", GenerationEndpointsTests.Lecture);
        await student.WaitUntilProcessedAsync(document.Id);
        _ollama.Gate = new TaskCompletionSource();
        var job = (await (await student.PostAsync($"/api/documents/{document.Id}/generate", new { count = 6, kinds = new[] { "Basic" }, generator = "Auto" }))
            .ReadAsync<GenerationJobDto>())!;
        await EventuallyAsync(() => Task.FromResult(_ollama.Chats), chats => chats > 0);

        await using (var other = new SqliteConnection($"Data Source={_database};Pooling=False"))
        {
            await other.OpenAsync();
            var locking = other.CreateCommand();
            locking.CommandText = "BEGIN IMMEDIATE";
            await locking.ExecuteNonQueryAsync();
            _ollama.Gate.SetResult(); // the answer arrives while nothing can be saved
            await Task.Delay(TimeSpan.FromSeconds(3));
            locking.CommandText = "ROLLBACK";
            await locking.ExecuteNonQueryAsync();
        }

        var finished = await EventuallyAsync(
            async () => (await student.GetAsync<GenerationJobDto>($"/api/generation-jobs/{job.Id}"))!,
            j => j.Status is not (GenerationJobStatus.Queued or GenerationJobStatus.Running));
        finished.Status.Should().Be(GenerationJobStatus.Succeeded, string.Join('\n', _api.Logs.Lines));
        var cards = (await student.GetAsync<List<CardDto>>($"/api/decks/{deck.Id}/cards"))!;
        cards.Should().HaveCount(finished.AiCards).And.HaveCount(6);
        cards.Select(c => c.Front).Should().OnlyHaveUniqueItems();
        (await student.GetAsync<DocumentDto>($"/api/documents/{document.Id}"))!.Status.Should().Be(DocumentStatus.Ready);
    }

    [Fact]
    public async Task AJobThatIsOnlyInTheDatabase_IsFoundAndFinished()
    {
        var student = await StudentClient.RegisterAsync(_api);
        var deck = await student.CreateDeckAsync();
        var document = await student.UploadOkAsync(deck.Id, "lecture.md", GenerationEndpointsTests.Lecture);
        await student.WaitUntilProcessedAsync(document.Id);
        var start = await student.PostAsync($"/api/documents/{document.Id}/generate", new { count = 2, kinds = new[] { "Basic" }, generator = "Auto" });
        var job = (await start.ReadAsync<GenerationJobDto>())!;
        Task<GenerationJobDto> ReadAsync() => student.GetAsync<GenerationJobDto>($"/api/generation-jobs/{job.Id}")!;
        (await EventuallyAsync(ReadAsync, j => j.Status == GenerationJobStatus.Succeeded)).Status.Should().Be(GenerationJobStatus.Succeeded);

        // As if the server had died in the middle: unfinished in the database, unknown to the queue.
        (await ExecuteAsync("UPDATE GenerationJobs SET Status = 'Running', RequestedCount = 4, FinishedAt = NULL; UPDATE Documents SET Status = 'Generating'")).Should().Be(2);

        var finished = await EventuallyAsync(ReadAsync, j => j.Status == GenerationJobStatus.Succeeded);
        finished.Status.Should().Be(GenerationJobStatus.Succeeded, string.Join('\n', _api.Logs.Lines));
        finished.AiCards.Should().Be(4, "it goes on where it stopped");
    }

    [Fact]
    public async Task ALockedDatabaseDuringExtraction_IsRepeatedLater()
    {
        var student = await StudentClient.RegisterAsync(_api);
        var deck = await student.CreateDeckAsync();
        var document = await student.UploadOkAsync(deck.Id, "notes.txt", Encoding.UTF8.GetBytes("# Cells\n\nCells are the units of life."));
        await using (var other = new SqliteConnection($"Data Source={_database};Pooling=False"))
        {
            await other.OpenAsync();
            var locking = other.CreateCommand();
            locking.CommandText = "BEGIN IMMEDIATE";
            await locking.ExecuteNonQueryAsync();
            await Task.Delay(TimeSpan.FromSeconds(2.5));
            locking.CommandText = "ROLLBACK";
            await locking.ExecuteNonQueryAsync();
        }

        var processed = await student.WaitUntilProcessedAsync(document.Id);

        processed.Status.Should().Be(DocumentStatus.Chunked, string.Join('\n', _api.Logs.Lines));
        processed.ChunkCount.Should().Be(1);
        (await student.ChunksAsync(document.Id)).Should().ContainSingle();
    }
}
