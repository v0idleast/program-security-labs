namespace StudyForge.Application.Documents;

/// <summary>
/// Hands documents to the background worker. The queue is in memory: documents that were queued
/// when the application stopped are found again by <see cref="DocumentProcessor.RecoverAsync"/>.
/// </summary>
public interface IDocumentProcessingQueue
{
    /// <summary>Adds a document to the queue. Queuing the same document twice is harmless.</summary>
    void Enqueue(Guid documentId);
}
