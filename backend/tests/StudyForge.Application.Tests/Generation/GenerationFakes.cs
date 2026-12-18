using StudyForge.Application.Cards;
using StudyForge.Application.Generation;
using StudyForge.Application.Tests.Decks;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Tests.Generation;

internal sealed class InMemoryJobs : InMemoryRepository<GenerationJob>, IGenerationJobRepository
{
    public bool DeckIsWritable { get; set; } = true;

    /// <summary>Runs before each save; may throw a conflict.</summary>
    public Action? OnSave { get; set; }

    public Task<GenerationJob?> FindActiveByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.Find(j => j.UserId == userId && j.IsActive));

    public Task<IReadOnlyList<GenerationJob>> ListActiveAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<GenerationJob>>([.. Items.Where(j => j.IsActive).OrderBy(j => j.CreatedAt)]);

    public Task<IReadOnlyList<GenerationJob>> ListLatestByDeckAsync(Guid deckId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<GenerationJob>>(Items);

    public Task<int> CountAiCardsSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken) =>
        Task.FromResult(Items.Where(j => j.UserId == userId && j.CreatedAt >= since).Sum(j => j.AiCards));

    public Task<bool> IsDeckWritableAsync(Guid deckId, CancellationToken cancellationToken) => Task.FromResult(DeckIsWritable);

    public override Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        OnSave?.Invoke();
        return base.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class FakeQuotaStore : IAiQuotaStore
{
    public int? Limit { get; set; }

    public bool IsBlocked { get; set; }

    public Task<bool> IsBlockedAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(IsBlocked);

    public Task<int?> GetDailyLimitAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(Limit);
}

internal sealed class FakeCatalog : IAiModelCatalog
{
    public GenerationProvider Provider { get; set; } = GenerationProvider.Ollama;

    public IReadOnlyList<AiModelInfo> Models { get; } =
    [
        new AiModelInfo("qwen3:8b", "8B", null, IsDefault: true, IsInstalled: true, 5, 10),
        new AiModelInfo("qwen3:4b", "4B", null, IsDefault: false, IsInstalled: true, 2, 6),
    ];

    public int MaxPassageTokens => 3000;

    public Task<AiAvailability> CheckAsync(CancellationToken cancellationToken) => Task.FromResult(new AiAvailability(true, null, Models));
}

internal sealed class RecordingGenerationQueue : IGenerationQueue
{
    public List<Guid> Queued { get; } = [];

    public List<Guid> Interrupted { get; } = [];

    public void Enqueue(Guid jobId) => Queued.Add(jobId);

    public void Interrupt(Guid jobId) => Interrupted.Add(jobId);
}

/// <summary>Generator whose answer a test chooses; by default it invents distinct cards about the first section.</summary>
internal sealed class FakeGenerator : ICardGenerator
{
    private static readonly string[] Subjects =
        ["mitosis", "osmosis", "enzymes", "ribosomes", "lysosomes", "vacuoles", "chromatin", "glucose", "insulin", "neurons", "plasma", "ferritin", "keratin", "collagen", "dopamine", "melanin"];

    private int _next;

    public List<CardGenerationRequest> Requests { get; } = [];

    public Func<CardGenerationRequest, CancellationToken, Task<CardGenerationResult>>? Behaviour { get; set; }

    public Task<CardGenerationResult> GenerateAsync(CardGenerationRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Behaviour?.Invoke(request, cancellationToken) ?? Task.FromResult(Result(request, Cards(request, request.Count)));
    }

    public List<GeneratedCard> Cards(CardGenerationRequest request, int count) =>
        [.. Enumerable.Range(0, count).Select(_ => Subjects[_next++ % Subjects.Length]).Select(s => new GeneratedCard(new BasicCardContent($"Define {s}?", $"Meaning of {s}"), null, request.Passage.Sections[0].ChunkId))];

    public static CardGenerationResult Result(CardGenerationRequest request, IReadOnlyList<GeneratedCard> cards) => request.UseAi
        ? new CardGenerationResult(cards, GenerationProvider.Ollama, request.Model, 0, 100, 50)
        : new CardGenerationResult(cards, GenerationProvider.RuleBased);
}

internal static class Passages
{
    public static Passage Of(string text, string? heading = null) => new([new PassageSection(Guid.NewGuid(), heading, text)]);

    public static Chunk Chunk(Guid documentId, int order, string text) =>
        Domain.Documents.Chunk.Create(documentId, order, new ChunkText($"Section {order}", text, TokenEstimator.Estimate(text)));
}
