using StudyForge.Application.Cards;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Generation;
using StudyForge.Application.Tests.Decks;
using StudyForge.Application.Tests.Documents;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Tests.Generation;

public sealed class GenerationProcessorTests
{
    private readonly InMemoryJobs _jobs = new();
    private readonly InMemoryDocuments _documents = new();
    private readonly InMemoryDecks _decks = new();
    private readonly InMemoryChunks _chunks = new();
    private readonly InMemoryCards _cards = new();
    private readonly FakeGenerator _generator = new();
    private readonly FakeQuotaStore _quota = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));
    private readonly AiSettings _settings = new();
    private readonly Deck _deck;
    private readonly Document _document;

    public GenerationProcessorTests()
    {
        _deck = Deck.Create(Guid.NewGuid(), "Biology", null, null, _clock.UtcNow);
        _decks.Add(_deck);
        _document = Document.Create(Guid.NewGuid(), _deck.Id, "notes.txt", DocumentFileType.PlainText, false, 100, "k/k.txt", _clock.UtcNow);
        _document.StartExtraction(_clock.UtcNow);
        _document.CompleteExtraction(null, 100, 3, _clock.UtcNow);
        _documents.Add(_document);
        _cards.ChunksOf = id => _chunks.Items.Where(c => c.DocumentId == id).Select(c => c.Id);
        for (var i = 0; i < 3; i++)
        {
            _chunks.Add(Passages.Chunk(_document.Id, i, string.Join(' ', Enumerable.Repeat($"word{i}", 350))));
        }
    }

    private GenerationProcessor Processor => new(
        _jobs, _documents, _decks, _chunks, _cards, _generator, new FakeCatalog(), new AiQuotaService(_jobs, _quota, _settings, _clock), _quota,
        new GenerationStopper(_jobs, _documents, _cards, _clock), _settings, _clock);

    private GenerationJob NewJob(int count = 10, RequestedGenerator generator = RequestedGenerator.Auto)
    {
        var ai = generator == RequestedGenerator.Auto;
        var job = GenerationJob.Create(
            _document.Id, _deck.OwnerId, count, [CardKind.Basic], generator, ai ? GenerationProvider.Ollama : GenerationProvider.RuleBased, ai ? "qwen3:8b" : null, _clock.UtcNow);
        _jobs.Add(job);
        _document.StartGeneration(_clock.UtcNow);
        return job;
    }

    private async Task RunAsync(GenerationJob job)
    {
        for (var i = 0; i < 50 && await Processor.RunStepAsync(job.Id, default, default); i++)
        {
        }
    }

    [Fact]
    public async Task AJob_SavesDraftsWithProvenance_StepByStep()
    {
        var job = NewJob();

        (await Processor.RunStepAsync(job.Id, default, default)).Should().BeTrue();
        _cards.Items.Should().NotBeEmpty("drafts of a finished step are visible at once");
        job.AiCards.Should().Be(_cards.Items.Count);
        await RunAsync(job);

        job.Status.Should().Be(GenerationJobStatus.Succeeded);
        job.AiCards.Should().Be(10);
        _document.Status.Should().Be(DocumentStatus.Ready);
        _cards.Items.Should().HaveCount(10).And.OnlyContain(c =>
            c.Status == CardStatus.Draft && c.Origin == CardOrigin.Ai && c.Provider == GenerationProvider.Ollama && c.Model == "qwen3:8b" && c.ChunkId != null);
        _generator.Requests.Select(r => r.Passage.Text).Distinct().Count().Should().BeGreaterThan(1, "cards are spread over the text");
    }

    [Fact]
    public async Task Duplicates_AreDropped_WithinTheAnswerAndAgainstTheDeck_IncludingRejectedCards()
    {
        var rejected = BasicCard.Create(_deck.Id, CardOrigin.Ai, "What is osmosis?", "Diffusion of water", null, _clock.UtcNow);
        rejected.Reject(_clock.UtcNow);
        _cards.Add(rejected);
        var job = NewJob(3);
        _generator.Behaviour = (r, _) => Task.FromResult(FakeGenerator.Result(r,
        [
            Card("what is OSMOSIS", "Diffusion of water"), Card("Where is DNA stored?", "In the nucleus"), Card("In which place is DNA stored?", "The nucleus"),
        ]));

        await RunAsync(job);

        _cards.Items.Where(c => c.Status == CardStatus.Draft).Should().ContainSingle().Which.Front.Should().Be("Where is DNA stored?");
        job.Status.Should().Be(GenerationJobStatus.Succeeded);
        job.DiscardedCards.Should().BeGreaterThan(2);
    }

    [Fact]
    public async Task NothingNew_FailsTheJob_ButNotTheDocument()
    {
        var job = NewJob();
        _generator.Behaviour = (r, _) => Task.FromResult(FakeGenerator.Result(r, []));

        await RunAsync(job);

        job.Status.Should().Be(GenerationJobStatus.Failed);
        job.ErrorMessage.Should().Be(GenerationProcessor.NoAiCardsMessage);
        _document.Status.Should().Be(DocumentStatus.Chunked);
    }

    [Fact]
    public async Task WhenTheAiIsUnavailable_RulesDoTheRest_AndTheReasonIsKept()
    {
        var job = NewJob();
        var failure = new CardGenerationException(GenerationFailure.Unavailable, "Ollama is not running.");
        _generator.Behaviour = (r, _) => Task.FromResult(FakeGenerator.Result(r with { UseAi = false }, _generator.Cards(r, 2)) with { Failure = r.UseAi ? failure : null });

        await RunAsync(job);

        _generator.Requests.Select(r => r.UseAi).Should().Equal(true, false);
        _generator.Requests[1].Passage.Sections.Should().HaveCount(3, "rules read the whole document at once");
        job.Should().BeEquivalentTo(new { Status = GenerationJobStatus.FallbackUsed, AiCards = 0, RuleCards = 4, FallbackReason = "Ollama is not running." });
        _cards.Items.Should().OnlyContain(c => c.Origin == CardOrigin.Rule && c.Provider == GenerationProvider.RuleBased && c.Model == null);
    }

    [Fact]
    public async Task ABadAnswer_UsesRulesForThatPassageOnly()
    {
        var job = NewJob(9);
        var failure = new CardGenerationException(GenerationFailure.InvalidResponse, "Unusable.");
        _generator.Behaviour = (r, _) => Task.FromResult(_generator.Requests.Count == 1
            ? FakeGenerator.Result(r with { UseAi = false }, _generator.Cards(r, 1)) with { Failure = failure }
            : FakeGenerator.Result(r, _generator.Cards(r, r.Count)));

        await RunAsync(job);

        _generator.Requests.Should().OnlyContain(r => r.UseAi);
        job.Should().BeEquivalentTo(new { Status = GenerationJobStatus.FallbackUsed, AiCards = 8, RuleCards = 1 });
    }

    [Fact]
    public async Task RuleBasedJobs_NeverUseTheAi()
    {
        var job = NewJob(2, RequestedGenerator.RuleBased);
        _generator.Behaviour = (r, _) => Task.FromResult(FakeGenerator.Result(r, _generator.Cards(r, 6)));

        await RunAsync(job);

        _generator.Requests.Should().ContainSingle().Which.UseAi.Should().BeFalse();
        job.Should().BeEquivalentTo(new { Status = GenerationJobStatus.Succeeded, RuleCards = 2, DiscardedCards = 0, FallbackReason = (string?)null });
    }

    [Fact]
    public async Task TheDailyLimit_IsNeverExceeded_AndRulesContinue()
    {
        _quota.Limit = 4;
        var job = NewJob(10);
        _generator.Behaviour = (r, _) => Task.FromResult(FakeGenerator.Result(r, _generator.Cards(r, r.UseAi ? r.Count : 1)));

        await RunAsync(job);

        job.Should().BeEquivalentTo(new { Status = GenerationJobStatus.FallbackUsed, AiCards = 4, RuleCards = 1, FallbackReason = "Your daily limit of 4 AI cards is used up." });
    }

    [Fact]
    public async Task TheDailyLimit_StartsAfreshAtMidnightUtc()
    {
        _quota.Limit = 5;
        await RunAsync(NewJob(5));
        _clock.UtcNow = new DateTimeOffset(2026, 12, 8, 0, 0, 1, TimeSpan.Zero);
        var job = NewJob(5);

        await RunAsync(job);

        job.AiCards.Should().Be(5);
    }

    [Fact]
    public async Task CancelledByTheStudent_WhileTheModelIsBusy_NothingMoreIsSaved()
    {
        var job = NewJob();
        using var interrupt = new CancellationTokenSource();
        _generator.Behaviour = async (_, token) =>
        {
            job.Cancel(_clock.UtcNow);
            await interrupt.CancelAsync();
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException("not reached");
        };

        (await Processor.RunStepAsync(job.Id, interrupt.Token, default)).Should().BeFalse();

        job.Status.Should().Be(GenerationJobStatus.Cancelled);
        _cards.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task CancelledJustBeforeSaving_TheStepIsDropped()
    {
        var job = NewJob();
        var saves = 0;
        _jobs.OnSave = () =>
        {
            if (++saves == 2)
            {
                throw new ConflictException("cancelled meanwhile");
            }
        };

        (await Processor.RunStepAsync(job.Id, default, default)).Should().BeFalse();
    }

    [Fact]
    public async Task OnShutdown_TheJobGoesBackToTheQueue_AndLaterContinuesWithoutRepeating()
    {
        var job = NewJob();
        await Processor.RunStepAsync(job.Id, default, default);
        var saved = _cards.Items.Count;
        var firstPassage = _generator.Requests[0].Passage.Text;
        using var stopping = new CancellationTokenSource();
        _generator.Behaviour = async (_, token) =>
        {
            await stopping.CancelAsync();
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException("not reached");
        };

        await Processor.Invoking(p => p.RunStepAsync(job.Id, stopping.Token, stopping.Token)).Should().ThrowAsync<OperationCanceledException>();
        job.Status.Should().Be(GenerationJobStatus.Queued);
        _document.Status.Should().Be(DocumentStatus.Generating);
        _cards.Items.Should().HaveCount(saved);

        _generator.Behaviour = null;
        await RunAsync(job);
        job.Status.Should().Be(GenerationJobStatus.Succeeded);
        _cards.Items.Should().HaveCount(10);
        _generator.Requests[2].Passage.Text.Should().NotBe(firstPassage);
    }

    [Fact]
    public async Task Recover_RequeuesInterruptedJobs_FailsHopelessOnes_AndReleasesOrphanedDocuments()
    {
        var job = NewJob();
        job.Start(0, _clock.UtcNow);
        (await Processor.RecoverAsync(default)).Should().Equal(job.Id);
        job.Status.Should().Be(GenerationJobStatus.Queued);
        _document.Status.Should().Be(DocumentStatus.Generating);

        job.Start(0, _clock.UtcNow);
        job.Requeue(_clock.UtcNow);
        job.Start(0, _clock.UtcNow);
        (await Processor.RecoverAsync(default)).Should().BeEmpty();

        job.Status.Should().Be(GenerationJobStatus.Failed);
        job.ErrorMessage.Should().Be(GenerationProcessor.InterruptedMessage);
        _document.Status.Should().Be(DocumentStatus.Chunked);
    }

    [Fact]
    public async Task AFailedSecondGeneration_KeepsTheSourcesOfTheFirstCards()
    {
        await RunAsync(NewJob(5));
        var sources = _cards.Items.ToDictionary(c => c.Id, c => c.ChunkId);
        _generator.Behaviour = (r, _) => Task.FromResult(FakeGenerator.Result(r, []));

        var second = NewJob(5);
        await RunAsync(second);

        second.Status.Should().Be(GenerationJobStatus.Failed);
        _document.Status.Should().Be(DocumentStatus.Ready);
        _cards.Items.ToDictionary(c => c.Id, c => c.ChunkId).Should().Equal(sources);
        _document.Invoking(d => d.StartGeneration(_clock.UtcNow)).Should().NotThrow("the student can simply try again");
    }

    [Fact]
    public async Task GenerateMore_StartsWithTextNotUsedYet()
    {
        _cards.Add(FromChunk(0));
        var job = NewJob(3);

        await RunAsync(job);

        _generator.Requests[0].Passage.Sections.Should().NotContain(s => s.ChunkId == _chunks.Items[0].Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ArchivingTheDeck_StopsTheJob(bool beforeTheStep)
    {
        var job = NewJob();
        if (beforeTheStep)
        {
            _deck.Archive(_clock.UtcNow);
        }
        else
        {
            _jobs.DeckIsWritable = false;
        }

        await RunAsync(job);

        job.Status.Should().Be(GenerationJobStatus.Cancelled);
        _cards.Items.Should().BeEmpty();
        _document.Status.Should().Be(DocumentStatus.Chunked);
    }

    [Fact]
    public async Task ADeletedDocument_FailsTheJob()
    {
        var job = NewJob();
        _documents.Remove(_document);
        await RunAsync(job);
        job.ErrorMessage.Should().Be(GenerationProcessor.DeletedMessage);
    }

    [Fact]
    public async Task FinishedAndUnknownJobs_AreSkipped()
    {
        var job = NewJob();
        job.Cancel(_clock.UtcNow);
        (await Processor.RunStepAsync(job.Id, default, default)).Should().BeFalse();
        (await Processor.RunStepAsync(Guid.NewGuid(), default, default)).Should().BeFalse();
        _generator.Requests.Should().BeEmpty();
    }

    private GeneratedCard Card(string question, string answer) => new(new BasicCardContent(question, answer), null, _chunks.Items[0].Id);

    private BasicCard FromChunk(int index)
    {
        var card = BasicCard.Create(_deck.Id, CardOrigin.Ai, "Old question?", "Old", null, _clock.UtcNow.AddDays(-1));
        card.SetSource(GenerationProvider.Ollama, "qwen3:8b", _chunks.Items[index].Id);
        return card;
    }
}
