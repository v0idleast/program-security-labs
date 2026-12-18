using StudyForge.Application.Abstractions;
using StudyForge.Application.Documents;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Tests.Decks;
using StudyForge.Domain.Documents;

namespace StudyForge.Application.Tests.Documents;

internal sealed class InMemoryDocuments : InMemoryRepository<Document>, IDocumentRepository
{
    /// <summary>Simulates the row being deleted by another request before the next save.</summary>
    public bool FailNextSaveAsDeleted { get; set; }

    public Task<IReadOnlyList<Document>> ListByDeckAsync(Guid deckId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Document>>([.. Items.Where(d => d.DeckId == deckId)]);

    public Task<long> SumSizeAsync(Guid ownerId, CancellationToken cancellationToken) => Task.FromResult(Items.Sum(d => (long)d.SizeBytes));

    public Task<IReadOnlyList<Document>> ListByStatusAsync(DocumentStatus status, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Document>>([.. Items.Where(d => d.Status == status)]);

    public override Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        if (FailNextSaveAsDeleted)
        {
            FailNextSaveAsDeleted = false;
            throw new ConflictException("deleted");
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class InMemoryChunks : InMemoryRepository<Chunk>, IChunkRepository
{
    public Task<IReadOnlyList<Chunk>> ListByDocumentAsync(Guid documentId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Chunk>>([.. Items.Where(c => c.DocumentId == documentId).OrderBy(c => c.Order)]);
}

internal sealed class FakeFileStorage : IFileStorage
{
    public Dictionary<string, byte[]> Files { get; } = [];

    public List<string> Deleted { get; } = [];

    public async Task SaveAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        Files[key] = buffer.ToArray();
    }

    public Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken) =>
        Files.TryGetValue(key, out var bytes)
            ? Task.FromResult<Stream>(new MemoryStream(bytes))
            : throw new FileNotFoundException("missing", key);

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        Files.Remove(key);
        Deleted.Add(key);
        return Task.CompletedTask;
    }
}

internal sealed class RecordingQueue : IDocumentProcessingQueue
{
    public List<Guid> Queued { get; } = [];

    public void Enqueue(Guid documentId) => Queued.Add(documentId);
}

/// <summary>Extractor whose behaviour a test chooses: return blocks, throw, or wait until cancelled.</summary>
internal sealed class FakeExtractor(DocumentFileType fileType) : ITextExtractor
{
    public DocumentFileType FileType => fileType;

    public Func<CancellationToken, Task<ExtractedText>> Behaviour { get; set; } =
        _ => Task.FromResult(new ExtractedText([TextBlock.Paragraph("Default paragraph text.")]));

    public int Calls { get; private set; }

    public Task<ExtractedText> ExtractAsync(Stream content, CancellationToken cancellationToken)
    {
        Calls++;
        return Behaviour(cancellationToken);
    }
}
