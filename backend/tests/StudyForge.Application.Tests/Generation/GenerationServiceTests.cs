using StudyForge.Application.Auditing;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Generation;
using StudyForge.Application.Tests.Auditing;
using StudyForge.Application.Tests.Decks;
using StudyForge.Application.Tests.Documents;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Tests.Generation;

public sealed class GenerationServiceTests
{
    private readonly InMemoryJobs _jobs = new();
    private readonly InMemoryDocuments _documents = new();
    private readonly InMemoryDecks _decks = new();
    private readonly RecordingGenerationQueue _queue = new();
    private readonly FakeCatalog _catalog = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));
    private readonly TestUser _user = new(Guid.NewGuid());
    private readonly AiSettings _settings = new();
    private readonly InMemoryAuditLog _audit = new();
    private readonly Deck _deck;
    private readonly Document _document;

    public GenerationServiceTests()
    {
        _deck = Deck.Create(_user.Id, "Biology", null, null, _clock.UtcNow);
        _decks.Add(_deck);
        _document = NewDocument();
    }

    private GenerationService Service => new(
        _jobs, _documents, _decks, new GenerationStopper(_jobs, _documents, new InMemoryCards(), _clock), _queue, _catalog, new AiQuotaService(_jobs, new FakeQuotaStore(), _settings, _clock), _settings, new AuditTrail(_audit, _clock), _user, _clock);

    private static GenerateCardsRequest Request(int count = 10, RequestedGenerator generator = RequestedGenerator.Auto, string? model = null) =>
        new(count, [CardKind.Basic], generator, model);

    private Document NewDocument()
    {
        var document = Document.Create(Guid.NewGuid(), _deck.Id, "a.txt", DocumentFileType.PlainText, false, 10, "k", _clock.UtcNow);
        document.StartExtraction(_clock.UtcNow);
        document.CompleteExtraction(null, 10, 1, _clock.UtcNow);
        _documents.Add(document);
        return document;
    }

    [Fact]
    public async Task Start_QueuesAJob_WithTheDefaultModel()
    {
        var job = await Service.StartAsync(_document.Id, Request(), default);

        job.Should().BeEquivalentTo(new { Status = GenerationJobStatus.Queued, Provider = GenerationProvider.Ollama, Model = "qwen3:8b", RequestedCount = 10, EstimatedSecondsLeft = 75 });
        _queue.Queued.Should().Equal(job.Id);
        _document.Status.Should().Be(DocumentStatus.Generating);
    }

    [Fact]
    public async Task Start_UsesTheChosenModel_OrNoneForRules()
    {
        (await Service.StartAsync(_document.Id, Request(model: "qwen3:4b"), default)).Model.Should().Be("qwen3:4b");
        _jobs.Items.Clear();
        var rules = await Service.StartAsync(NewDocument().Id, Request(generator: RequestedGenerator.RuleBased, model: "anything"), default);
        rules.Should().BeEquivalentTo(new { Provider = GenerationProvider.RuleBased, Model = (string?)null, EstimatedSecondsLeft = (int?)null });
    }

    [Theory]
    [InlineData(0, "qwen3:8b", "count")]
    [InlineData(31, "qwen3:8b", "count")]
    [InlineData(5, "llama3:70b", "model")]
    [InlineData(5, "gpt-oss:120b-cloud", "model")]
    [InlineData(5, "", "model")]
    public async Task Start_RefusesBadInput(int count, string model, string field)
    {
        var error = (await Service.Invoking(s => s.StartAsync(_document.Id, Request(count, model: model), default)).Should().ThrowAsync<RequestValidationException>()).Which;
        error.Errors.Should().ContainKey(field);
        _document.Status.Should().Be(DocumentStatus.Chunked);
    }

    [Fact]
    public async Task Start_RefusesMissingOrUnknownKinds()
    {
        await Service.Invoking(s => s.StartAsync(_document.Id, new GenerateCardsRequest(5, null), default)).Should().ThrowAsync<RequestValidationException>();
        await Service.Invoking(s => s.StartAsync(_document.Id, new GenerateCardsRequest(5, []), default)).Should().ThrowAsync<RequestValidationException>();
        await Service.Invoking(s => s.StartAsync(_document.Id, new GenerateCardsRequest(5, [(CardKind)99]), default)).Should().ThrowAsync<RequestValidationException>();
    }

    [Fact]
    public async Task Start_AllowsOneActiveJobPerStudent()
    {
        await Service.StartAsync(_document.Id, Request(), default);
        await Service.Invoking(s => s.StartAsync(_document.Id, Request(), default)).Should().ThrowAsync<ConflictException>();
        await Service.Invoking(s => s.StartAsync(NewDocument().Id, Request(), default)).Should().ThrowAsync<ConflictException>();
        _queue.Queued.Should().ContainSingle();
    }

    [Fact]
    public async Task Start_NeedsReadyText_AndAnActiveDeck()
    {
        var fresh = Document.Create(Guid.NewGuid(), _deck.Id, "b.txt", DocumentFileType.PlainText, false, 10, "k", _clock.UtcNow);
        _documents.Add(fresh);
        await Service.Invoking(s => s.StartAsync(fresh.Id, Request(), default)).Should().ThrowAsync<InvalidStateTransitionException>();
        _deck.Archive(_clock.UtcNow);
        await Service.Invoking(s => s.StartAsync(_document.Id, Request(), default)).Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task AnotherStudent_SeesNothing()
    {
        var job = await Service.StartAsync(_document.Id, Request(), default);
        _user.Id = Guid.NewGuid();

        await Service.Invoking(s => s.StartAsync(_document.Id, Request(), default)).Should().ThrowAsync<EntityNotFoundException>();
        await Service.Invoking(s => s.GetAsync(job.Id, default)).Should().ThrowAsync<EntityNotFoundException>();
        await Service.Invoking(s => s.CancelAsync(job.Id, default)).Should().ThrowAsync<EntityNotFoundException>();
        await Service.Invoking(s => s.ListByDeckAsync(_deck.Id, default)).Should().ThrowAsync<EntityNotFoundException>();
        (await Service.GetStatusAsync(default)).ActiveJobId.Should().BeNull();
    }

    [Fact]
    public async Task Cancel_StopsTheJob_FreesTheDocument_AndIsHarmlessTwice()
    {
        var job = await Service.StartAsync(_document.Id, Request(), default);

        (await Service.CancelAsync(job.Id, default)).Status.Should().Be(GenerationJobStatus.Cancelled);
        (await Service.CancelAsync(job.Id, default)).Status.Should().Be(GenerationJobStatus.Cancelled);

        _document.Status.Should().Be(DocumentStatus.Chunked);
        _queue.Interrupted.Should().Equal(job.Id);
    }

    [Fact]
    public async Task Cancel_OfAFinishedJob_IsRefused()
    {
        var job = await Service.StartAsync(_document.Id, Request(), default);
        _jobs.Items[0].Start(0, _clock.UtcNow);
        _jobs.Items[0].Complete(_clock.UtcNow);
        await Service.Invoking(s => s.CancelAsync(job.Id, default)).Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Progress_IsEstimatedFromTheMeasuredSpeed()
    {
        var job = await Service.StartAsync(_document.Id, Request(), default);
        _jobs.Items[0].Start(0, _clock.UtcNow);
        _jobs.Items[0].RecordStep(4, 0, 0, 0, 0, _clock.UtcNow);
        _clock.UtcNow = _clock.UtcNow.AddSeconds(20);

        (await Service.GetAsync(job.Id, default)).EstimatedSecondsLeft.Should().Be(30);
    }

    [Fact]
    public async Task Status_ShowsModelsAndQuota()
    {
        var status = await Service.GetStatusAsync(default);
        status.Quota.Should().Be(new AiQuotaDto(200, 0, 200));
        status.Models.Select(m => m.Name).Should().Equal("qwen3:8b", "qwen3:4b");
    }
}
