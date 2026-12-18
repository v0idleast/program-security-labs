using System.Threading.Channels;
using StudyForge.Application.Documents;

namespace StudyForge.Infrastructure.Documents;

/// <summary>In-memory queue of document ids between the API (writer) and <see cref="DocumentProcessingWorker"/> (single reader).</summary>
public sealed class DocumentProcessingQueue : IDocumentProcessingQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });

    public void Enqueue(Guid documentId) => _channel.Writer.TryWrite(documentId);

    /// <summary>Waits until an id is available; <c>false</c> when the queue is completed.</summary>
    public ValueTask<bool> WaitToReadAsync(CancellationToken cancellationToken) => _channel.Reader.WaitToReadAsync(cancellationToken);

    /// <summary>Takes the next id without waiting.</summary>
    public bool TryRead(out Guid documentId) => _channel.Reader.TryRead(out documentId);
}
