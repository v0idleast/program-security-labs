using System.Net;
using System.Text;
using Microsoft.Data.Sqlite;
using StudyForge.Api.IntegrationTests.Admin;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Documents;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Documents;
using StudyForge.Application.Generation;
using StudyForge.Application.Reviews;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;
using StudyForge.Infrastructure.Generation;

namespace StudyForge.Api.IntegrationTests.Generation;

/// <summary>The whole path document → job → drafts → review, with a pretend Ollama in place of the network.</summary>
public sealed class GenerationEndpointsTests : IDisposable
{
    private readonly FakeOllama _ollama = new();
    private readonly StudyForgeApiFactory _api;

    public GenerationEndpointsTests()
    {
        _api = new StudyForgeApiFactory { OllamaHandler = _ollama };
    }

    public void Dispose() => _api.Dispose();

    internal static readonly byte[] Lecture = Encoding.UTF8.GetBytes(
        "# Part one\n\n" + string.Join(' ', Enumerable.Range(0, 40).Select(i => $"The term{i} meaning matters."))
        + "\n\n# Part two\n\nOsmosis is the diffusion of water through a membrane. Mitosis is the division of a cell.");

    private static object Body(int count = 6, RequestedGenerator generator = RequestedGenerator.Auto, string? model = null, params string[] kinds) =>
        new { count, kinds = kinds.Length > 0 ? kinds : ["Basic"], generator = generator.ToString(), model };

    private async Task<(StudentClient Student, Guid DeckId, Guid DocumentId)> ReadyDocumentAsync(StudyForgeApiFactory? api = null)
    {
        var student = await StudentClient.RegisterAsync(api ?? _api);
        var deckId = (await student.CreateDeckAsync()).Id;
        var id = (await student.UploadOkAsync(deckId, "lecture.md", Lecture)).Id;
        (await student.WaitUntilProcessedAsync(id)).Status.Should().Be(DocumentStatus.Chunked);
        return (student, deckId, id);
    }

    private static async Task<GenerationJobDto> StartAsync(StudentClient student, Guid documentId, object? body = null)
    {
        var response = await student.PostAsync($"/api/documents/{documentId}/generate", body ?? Body());
        response.StatusCode.Should().Be(HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        return (await response.ReadAsync<GenerationJobDto>())!;
    }

    private async Task<GenerationJobDto> WaitAsync(StudentClient student, Guid jobId, Func<GenerationJobDto, bool>? until = null)
    {
        until ??= j => j.Status is not (GenerationJobStatus.Queued or GenerationJobStatus.Running);
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            var job = (await student.GetAsync<GenerationJobDto>($"/api/generation-jobs/{jobId}"))!;
            if (until(job))
            {
                return job;
            }

            DateTime.UtcNow.Should().BeBefore(deadline, string.Join('\n', _api.Logs.Lines));
            await Task.Delay(30);
        }
    }

    private static async Task<List<CardDto>> CardsAsync(StudentClient student, Guid deckId) => (await student.GetAsync<List<CardDto>>($"/api/decks/{deckId}/cards"))!;

    private static async Task<DocumentStatus> StatusAsync(StudentClient student, Guid documentId) =>
        (await student.GetAsync<DocumentDto>($"/api/documents/{documentId}"))!.Status;

    private async Task WaitForChatAsync(int chats = 1)
    {
        for (var i = 0; i < 400 && _ollama.Chats < chats; i++)
        {
            await Task.Delay(25);
        }

        _ollama.Chats.Should().BeGreaterThanOrEqualTo(chats);
    }

    [Fact]
    public async Task FromDocumentToReview()
    {
        var (student, deckId, documentId) = await ReadyDocumentAsync();

        var job = await WaitAsync(student, (await StartAsync(student, documentId, Body(6, model: "qwen3:4b"))).Id);

        job.Should().BeEquivalentTo(new { Status = GenerationJobStatus.Succeeded, AiCards = 6, RuleCards = 0, Model = "qwen3:4b", FallbackReason = (string?)null });
        (await StatusAsync(student, documentId)).Should().Be(DocumentStatus.Ready);
        var drafts = await CardsAsync(student, deckId);
        drafts.Should().HaveCount(6).And.OnlyContain(c =>
            c.Status == CardStatus.Draft && c.Origin == CardOrigin.Ai && c.Provider == GenerationProvider.Ollama && c.Model == "qwen3:4b" && c.ChunkId != null);
        (await student.GetAsync<ReviewQueueDto>("/api/reviews/due"))!.Cards.Should().BeEmpty("drafts are not reviewed");

        var source = await student.GetAsync<CardSourceDto>($"/api/cards/{drafts[0].Id}/source");
        source!.DocumentName.Should().Be("lecture.md");
        source.Text.Should().Contain("term");

        (await student.PostAsync($"/api/cards/{drafts[0].Id}/reject")).EnsureSuccessStatusCode();
        (await student.PutAsync($"/api/cards/{drafts[1].Id}", new UpdateCardRequest(new BasicCardContent("Edited?", "Yes"), null))).EnsureSuccessStatusCode();
        (await student.PostAsync("/api/cards/bulk-accept", new BulkAcceptRequest(deckId, null))).EnsureSuccessStatusCode();

        var queue = (await student.GetAsync<ReviewQueueDto>("/api/reviews/due"))!;
        queue.Cards.Should().HaveCount(5);
        (await student.PostAsync("/api/reviews", new { cardId = drafts[1].Id, grade = 4, elapsedMs = 10 })).EnsureSuccessStatusCode();
        var reviewed = await student.GetAsync<CardDto>($"/api/cards/{drafts[1].Id}");
        reviewed.Should().BeEquivalentTo(new { Front = "Edited?", Status = CardStatus.Learning, Origin = CardOrigin.Ai, Model = "qwen3:4b" });
    }

    [Fact]
    public async Task OllamaNotRunning_GivesRuleBasedCards_WithTheReason()
    {
        _ollama.IsRunning = false;
        var (student, deckId, documentId) = await ReadyDocumentAsync();

        var status = await student.GetAsync<AiStatusDto>("/api/ai/status");
        status.Should().BeEquivalentTo(new { IsAvailable = false, Reason = OllamaClient.NotRunningMessage });
        (await student.Http.GetAsync("/api/health")).StatusCode.Should().Be(HttpStatusCode.OK, "a stopped Ollama is not an unhealthy application");

        var job = await WaitAsync(student, (await StartAsync(student, documentId)).Id);

        job.Should().BeEquivalentTo(new { Status = GenerationJobStatus.FallbackUsed, AiCards = 0, RuleCards = 2, FallbackReason = OllamaClient.NotRunningMessage });
        (await CardsAsync(student, deckId)).Should().OnlyContain(c => c.Origin == CardOrigin.Rule && c.Provider == GenerationProvider.RuleBased && c.Model == null);
    }

    [Fact]
    public async Task AMissingModel_IsShownAndFallsBack()
    {
        _ollama.Installed = ["qwen3:4b"];
        var (student, _, documentId) = await ReadyDocumentAsync();

        (await student.GetAsync<AiStatusDto>("/api/ai/status"))!.Models.Select(m => (m.Name, m.IsInstalled)).Should().Equal(("qwen3:8b", false), ("qwen3:4b", true));
        var job = await WaitAsync(student, (await StartAsync(student, documentId)).Id);

        job.FallbackReason.Should().Be("The AI model qwen3:8b is not installed in Ollama.");
        _ollama.Chats.Should().Be(0);
    }

    [Fact]
    public async Task MalformedAnswers_FallBackPerPassage_AndNothingInvalidIsSaved()
    {
        _ollama.FixedAnswer = """{"cards":[{"question":"<script>alert(1)</script>","answer":"hacked"},{"nope":1}]}""";
        var (student, deckId, documentId) = await ReadyDocumentAsync();

        var job = await WaitAsync(student, (await StartAsync(student, documentId)).Id);

        job.AiCards.Should().Be(0);
        job.FallbackReason.Should().Be(LlmCardGenerator.UnusableMessage);
        (await CardsAsync(student, deckId)).Should().OnlyContain(c => c.Origin == CardOrigin.Rule);
    }

    [Fact]
    public async Task RuleBasedOnRequest_NeverAsksTheModel()
    {
        var (student, deckId, documentId) = await ReadyDocumentAsync();

        var job = await WaitAsync(student, (await StartAsync(student, documentId, Body(5, RequestedGenerator.RuleBased, null, "Basic", "Cloze"))).Id);

        job.Should().BeEquivalentTo(new { Status = GenerationJobStatus.Succeeded, Provider = GenerationProvider.RuleBased, RuleCards = 2 });
        (await CardsAsync(student, deckId)).Should().HaveCount(2);
        _ollama.Chats.Should().Be(0);

        var again = await WaitAsync(student, (await StartAsync(student, documentId, Body(5, RequestedGenerator.RuleBased, null, "Basic", "Cloze"))).Id);
        again.Should().BeEquivalentTo(new { Status = GenerationJobStatus.Failed, ErrorMessage = GenerationProcessor.NoRuleCardsMessage });
        (await StatusAsync(student, documentId)).Should().Be(DocumentStatus.Ready);
    }

    [Fact]
    public async Task Cancel_AbortsTheModelRequest_AndKeepsTheDocumentUsable()
    {
        _ollama.Gate = new TaskCompletionSource();
        var (student, deckId, documentId) = await ReadyDocumentAsync();
        var job = await StartAsync(student, documentId);
        await WaitForChatAsync();
        (await student.Http.DeleteAsync($"/api/documents/{documentId}")).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await (await student.PostAsync($"/api/generation-jobs/{job.Id}/cancel")).ReadAsync<GenerationJobDto>())!.Status.Should().Be(GenerationJobStatus.Cancelled);

        for (var i = 0; i < 200 && _ollama.Aborted == 0; i++)
        {
            await Task.Delay(25);
        }

        _ollama.Aborted.Should().Be(1);
        (await CardsAsync(student, deckId)).Should().BeEmpty();
        (await StatusAsync(student, documentId)).Should().Be(DocumentStatus.Chunked);

        _ollama.Gate = null;
        var next = await WaitAsync(student, (await StartAsync(student, documentId)).Id);
        next.Status.Should().Be(GenerationJobStatus.Succeeded, "the worker goes on after a cancelled job");
        (await student.PostAsync($"/api/generation-jobs/{next.Id}/cancel")).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DuplicateSubmissions_CreateOneJob()
    {
        _ollama.Gate = new TaskCompletionSource();
        var (student, deckId, documentId) = await ReadyDocumentAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => student.PostAsync($"/api/documents/{documentId}/generate", Body())));

        responses.Count(r => r.StatusCode == HttpStatusCode.Accepted).Should().Be(1);
        responses.Where(r => r.StatusCode != HttpStatusCode.Accepted).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Conflict);
        var jobs = await student.GetAsync<List<GenerationJobDto>>($"/api/decks/{deckId}/generation-jobs");
        (await student.GetAsync<AiStatusDto>("/api/ai/status"))!.ActiveJobId.Should().Be(jobs!.Single().Id);
        _ollama.Gate.SetResult();
        (await WaitAsync(student, jobs![0].Id)).AiCards.Should().Be(6);
    }

    [Fact]
    public async Task Jobs_RunOneAtATime_AcrossStudents()
    {
        _ollama.Gate = new TaskCompletionSource();
        var (ann, _, annDocument) = await ReadyDocumentAsync();
        var (bob, _, bobDocument) = await ReadyDocumentAsync();
        var first = await StartAsync(ann, annDocument);
        await WaitForChatAsync();

        var second = await StartAsync(bob, bobDocument);

        second.JobsAhead.Should().Be(1);
        _ollama.Chats.Should().Be(1);
        _ollama.Gate.SetResult();
        (await WaitAsync(ann, first.Id)).Status.Should().Be(GenerationJobStatus.Succeeded);
        (await WaitAsync(bob, second.Id)).Status.Should().Be(GenerationJobStatus.Succeeded);
    }

    [Fact]
    public async Task AnotherStudent_CannotSeeOrTouchAnything()
    {
        var (ann, deckId, documentId) = await ReadyDocumentAsync();
        var job = await WaitAsync(ann, (await StartAsync(ann, documentId)).Id);
        var card = (await CardsAsync(ann, deckId))[0];
        var bob = await StudentClient.RegisterAsync(_api);

        (await bob.PostAsync($"/api/documents/{documentId}/generate", Body())).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.Http.GetAsync($"/api/generation-jobs/{job.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.PostAsync($"/api/generation-jobs/{job.Id}/cancel")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.Http.GetAsync($"/api/decks/{deckId}/generation-jobs")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.Http.GetAsync($"/api/cards/{card.Id}/source")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.GetAsync<AiStatusDto>("/api/ai/status"))!.Quota.Used.Should().Be(0);
        (await ann.GetAsync<AiStatusDto>("/api/ai/status"))!.Quota.Used.Should().Be(6);
    }

    [Theory]
    [InlineData("GET", "/api/ai/status")]
    [InlineData("GET", "/api/generation-jobs/6f1c2a8e-0000-4000-8000-000000000001")]
    [InlineData("POST", "/api/generation-jobs/6f1c2a8e-0000-4000-8000-000000000001/cancel")]
    [InlineData("POST", "/api/documents/6f1c2a8e-0000-4000-8000-000000000001/generate")]
    public async Task Anonymous_IsRefused(string method, string url) =>
        (await _api.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task InvalidRequests_AreRefused()
    {
        var (student, deckId, documentId) = await ReadyDocumentAsync();
        foreach (var body in new[] { Body(0), Body(31), Body(5, model: "llama3"), Body(5, kinds: "Essay"), new { count = 5 } })
        {
            (await student.PostAsync($"/api/documents/{documentId}/generate", body)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        (await student.PostAsync($"/api/decks/{deckId}/archive")).EnsureSuccessStatusCode();
        (await student.PostAsync($"/api/documents/{documentId}/generate", Body())).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DeletingTheMaterial_KeepsCardsAndUsedQuota()
    {
        var (student, deckId, documentId) = await ReadyDocumentAsync();
        await WaitAsync(student, (await StartAsync(student, documentId)).Id);

        (await student.Http.DeleteAsync($"/api/documents/{documentId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var cards = await CardsAsync(student, deckId);
        cards.Should().HaveCount(6).And.OnlyContain(c => c.ChunkId == null && c.Model == "qwen3:8b");
        (await student.Http.GetAsync($"/api/cards/{cards[0].Id}/source")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await student.GetAsync<AiStatusDto>("/api/ai/status"))!.Quota.Used.Should().Be(6);
    }

    [Fact]
    public async Task TheDailyLimit_IsEnforced()
    {
        using var api = new StudyForgeApiFactory(
            $"Data Source=quota-{Guid.NewGuid():N};Mode=Memory;Cache=Shared", null, new Dictionary<string, string> { ["Ai:DailyCardQuota"] = "4" }) { OllamaHandler = _ollama };
        var (student, _, documentId) = await ReadyDocumentAsync(api);

        var job = await WaitAsync(student, (await StartAsync(student, documentId)).Id);

        job.Should().BeEquivalentTo(new { Status = GenerationJobStatus.FallbackUsed, AiCards = 4, RuleCards = 2 });
        (await student.GetAsync<AiStatusDto>("/api/ai/status"))!.Quota.Should().Be(new AiQuotaDto(4, 4, 0));
    }

    [Theory]
    [InlineData("Ai:Ollama:BaseUrl", "http://example.com:11434")]
    [InlineData("Ai:Ollama:Model", "huge:cloud")]
    public void UnsafeSettings_StopTheApplication(string key, string value)
    {
        using var api = new StudyForgeApiFactory($"Data Source=bad-{Guid.NewGuid():N};Mode=Memory;Cache=Shared", null, new Dictionary<string, string> { [key] = value });
        api.Invoking(a => a.CreateClient()).Should().Throw<Exception>().WithMessage("*Ai:Ollama*");
    }

    [Fact]
    public async Task AfterARestart_AnInterruptedJobContinues_AndCardSourcesSurvive()
    {
        var database = Path.Combine(Path.GetTempPath(), $"studyforge-generation-{Guid.NewGuid():N}.db");
        var storage = Path.Combine(Path.GetTempPath(), $"studyforge-generation-{Guid.NewGuid():N}");
        try
        {
            Guid jobId, deckId, documentId;
            Dictionary<Guid, Guid?> firstSources;
            System.Net.Http.Headers.AuthenticationHeaderValue? token;
            var key = new Dictionary<string, string> { ["Jwt:SigningKey"] = new string('k', 40) };
            using (var first = new StudyForgeApiFactory($"Data Source={database}", storage, key) { OllamaHandler = _ollama })
            {
                (var student, deckId, documentId) = await ReadyDocumentAsync(first);
                token = student.Http.DefaultRequestHeaders.Authorization;
                jobId = (await StartAsync(student, documentId, Body(12))).Id;
                await WaitAsync(student, jobId);
                firstSources = (await CardsAsync(student, deckId)).ToDictionary(c => c.Id, c => c.ChunkId);

                _ollama.Gate = new TaskCompletionSource();
                var chats = _ollama.Chats;
                jobId = (await StartAsync(student, documentId, Body(12))).Id;
                await WaitForChatAsync(chats + 1);
            } // the application stops in the middle of a model request

            _ollama.Gate = null;
            using var second = new StudyForgeApiFactory($"Data Source={database}", storage, key) { OllamaHandler = _ollama };
            var http = second.CreateClient();
            http.DefaultRequestHeaders.Authorization = token;
            var job = await PollAsync<GenerationJobDto>(http, $"/api/generation-jobs/{jobId}", j => j.Status is not (GenerationJobStatus.Queued or GenerationJobStatus.Running));

            job.Status.Should().Be(GenerationJobStatus.Succeeded);
            job.AiCards.Should().Be(12);
            var cards = await PollAsync<List<CardDto>>(http, $"/api/decks/{deckId}/cards", _ => true);
            cards.Should().HaveCount(24);
            cards.Select(c => c.Front).Should().OnlyHaveUniqueItems();
            cards.Should().OnlyContain(c => c.ChunkId != null);
            cards.Where(c => firstSources.ContainsKey(c.Id)).ToDictionary(c => c.Id, c => c.ChunkId).Should().BeEquivalentTo(firstSources);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(database);
            if (Directory.Exists(storage))
            {
                Directory.Delete(storage, recursive: true);
            }
        }
    }

    private static async Task<T> PollAsync<T>(HttpClient http, string url, Func<T, bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            var value = (await System.Net.Http.Json.HttpClientJsonExtensions.GetFromJsonAsync<T>(http, url, ApiJson.Options))!;
            if (done(value) || DateTime.UtcNow > deadline)
            {
                return value;
            }

            await Task.Delay(50);
        }
    }

    /// <summary>The running job stops (also the model request), the waiting one never starts, and unblocking starts neither again.</summary>
    [Fact]
    public async Task BlockingAccounts_CancelsTheirRunningAndWaitingJobs()
    {
        var (running, runningDeck, runningDocument) = await ReadyDocumentAsync();
        var (waiting, waitingDeck, waitingDocument) = await ReadyDocumentAsync();
        _ollama.Gate = new TaskCompletionSource();
        await StartAsync(running, runningDocument);
        await WaitForChatAsync();
        await StartAsync(waiting, waitingDocument);
        var admin = await StudentClient.AdminAsync(_api);

        await admin.BlockAsync(waiting.UserId).OkAsync();
        await admin.BlockAsync(running.UserId).OkAsync();

        for (var i = 0; i < 400 && _ollama.Aborted == 0; i++)
        {
            await Task.Delay(25);
        }

        _ollama.Aborted.Should().Be(1, "the model must not go on working for a blocked account");
        _ollama.Gate.SetResult();
        foreach (var (email, deckId, documentId, userId) in new[]
        {
            (running.Email, runningDeck, runningDocument, running.UserId), (waiting.Email, waitingDeck, waitingDocument, waiting.UserId),
        })
        {
            await admin.UnblockAsync(userId).OkAsync();
            var student = await StudentClient.SignInAsync(_api, email);
            var job = (await student.GetAsync<List<GenerationJobDto>>($"/api/decks/{deckId}/generation-jobs"))!.Single();
            job.Status.Should().Be(GenerationJobStatus.Cancelled);
            (await StatusAsync(student, documentId)).Should().Be(DocumentStatus.Chunked);
            (await CardsAsync(student, deckId)).Should().BeEmpty();
            (await WaitAsync(student, (await StartAsync(student, documentId)).Id)).Status.Should().Be(GenerationJobStatus.Succeeded, "they can start again");
        }

        _ollama.Chats.Should().BeLessThanOrEqualTo(1 + (2 * 3), "the waiting job never reached the model");
    }
}
