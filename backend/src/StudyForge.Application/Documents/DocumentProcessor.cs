using System.Globalization;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Documents;

namespace StudyForge.Application.Documents;

/// <summary>
/// The text pipeline run by the background worker for one document:
/// read the stored file → extract blocks (<see cref="ITextExtractor"/>) → normalise
/// (<see cref="TextNormalizer"/>) → split into chunks (<see cref="TextChunker"/>) → save.
/// It also recovers documents whose processing was interrupted by a shutdown or crash.
/// </summary>
public sealed class DocumentProcessor(
    IDocumentRepository documents,
    IChunkRepository chunks,
    IFileStorage storage,
    TextExtractorFactory extractors,
    DocumentSettings settings,
    IClock clock)
{
    /// <summary>Shown when the text is empty after extraction.</summary>
    public const string NoTextMessage = "No text was found in this document.";

    /// <summary>Shown when the stored file is gone.</summary>
    public const string MissingFileMessage = "The uploaded file is missing. Delete this material and upload it again.";

    /// <summary>Shown when the stored file is not the one that was uploaded.</summary>
    public const string DamagedFileMessage = "The stored file was damaged or changed on the server. Upload it again.";

    /// <summary>Shown when extraction exceeds the time limit.</summary>
    public const string TimeoutMessage = "Processing took too long. Try a smaller document or split it into parts.";

    /// <summary>Shown for unexpected errors (details are logged by the worker, not shown).</summary>
    public const string UnexpectedErrorMessage = "Something went wrong while reading this document. Try again later.";

    /// <summary>Shown when processing was interrupted more often than allowed.</summary>
    public const string InterruptedMessage = "Processing was interrupted several times. Retry, or upload a smaller or simpler file.";

    /// <summary>
    /// Prepares the queue after a start: documents left in <see cref="DocumentStatus.Extracting"/> by a
    /// stopped or crashed worker go back to the queue (or fail after too many attempts), then the ids of all
    /// queued documents are returned, oldest first, for the worker to enqueue.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> RecoverAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        foreach (var document in await documents.ListByStatusAsync(DocumentStatus.Extracting, cancellationToken))
        {
            if (document.ProcessingAttempts >= settings.MaxProcessingAttempts)
            {
                document.Fail(InterruptedMessage, now);
            }
            else
            {
                document.Requeue(now);
            }
        }

        await documents.SaveChangesAsync(cancellationToken);
        var queued = await documents.ListByStatusAsync(DocumentStatus.Uploaded, cancellationToken);
        return [.. queued.OrderBy(d => d.CreatedAt).Select(d => d.Id)];
    }

    /// <summary>
    /// Processes one queued document: <c>Uploaded → Extracting → Chunked</c>, or <c>→ Failed</c> with a
    /// message for the student. Documents that are not queued (already processed, deleted) are skipped,
    /// so a duplicate queue entry is harmless.
    /// </summary>
    /// <param name="documentId">Document to process.</param>
    /// <param name="stoppingToken">Cancelled when the application stops; the document then goes back to the queue.</param>
    /// <returns>The resulting status, or <c>null</c> when the document does not exist (any more).</returns>
    /// <exception cref="OperationCanceledException">The application is stopping.</exception>
    public async Task<DocumentStatus?> ProcessAsync(Guid documentId, CancellationToken stoppingToken)
    {
        var document = await documents.FindByIdAsync(documentId, stoppingToken);
        if (document is null || document.Status != DocumentStatus.Uploaded)
        {
            return document?.Status;
        }

        document.StartExtraction(clock.UtcNow);
        if (!await TrySaveAsync(stoppingToken))
        {
            return null;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(settings.ProcessingTimeout);
        try
        {
            var result = await ExtractAsync(document, timeout.Token);
            foreach (var old in await chunks.ListByDocumentAsync(document.Id, CancellationToken.None))
            {
                chunks.Remove(old);
            }

            for (var i = 0; i < result.Chunks.Count; i++)
            {
                chunks.Add(Chunk.Create(document.Id, i, result.Chunks[i]));
            }

            document.CompleteExtraction(result.PageCount, result.CharacterCount, result.Chunks.Count, clock.UtcNow);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            document.Requeue(clock.UtcNow);
            await TrySaveAsync(CancellationToken.None);
            throw;
        }
        catch (OperationCanceledException)
        {
            document.Fail(TimeoutMessage, clock.UtcNow);
        }
        catch (DocumentExtractionException e)
        {
            document.Fail(e.Message, clock.UtcNow);
        }
        catch (FileNotFoundException)
        {
            document.Fail(MissingFileMessage, clock.UtcNow);
        }
        catch (StoredFileDamagedException)
        {
            document.Fail(DamagedFileMessage, clock.UtcNow);
        }
        catch (Exception)
        {
            // Unknown failure (a bug or a library crash): the student sees a generic message, the worker logs the details.
            document.Fail(UnexpectedErrorMessage, clock.UtcNow);
            await TrySaveAsync(CancellationToken.None);
            throw;
        }

        return await TrySaveAsync(CancellationToken.None) ? document.Status : null;
    }

    private async Task<ExtractionResult> ExtractAsync(Document document, CancellationToken cancellationToken)
    {
        ExtractedText extracted;
        var stream = await storage.OpenReadAsync(document.StorageKey, cancellationToken);
        await using (stream)
        {
            extracted = await extractors.For(document.FileType).ExtractAsync(stream, cancellationToken);
        }

        var blocks = extracted.Blocks.Select(TextNormalizer.Normalize).Where(b => b.Text.Length > 0).ToList();
        if (blocks.Count == 0)
        {
            throw new DocumentExtractionException(NoTextMessage);
        }

        if (blocks.TrueForAll(b => b.Kind == TextBlockKind.Heading))
        {
            // Only headings (e.g. a slide outline): keep their text as body text instead of losing it.
            blocks = [.. blocks.Select(b => TextBlock.Paragraph(b.Text))];
        }

        var characters = blocks.Sum(b => b.Text.Length);
        if (characters > settings.MaxTextCharacters)
        {
            throw new DocumentExtractionException(string.Format(
                CultureInfo.InvariantCulture,
                "The document is too long ({0:N0} characters of text; the limit is {1:N0}). Split it into smaller parts.",
                characters,
                settings.MaxTextCharacters));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ExtractionResult(TextChunker.Split(blocks, settings.MaxChunkTokens), extracted.PageCount, characters);
    }

    /// <summary>Saves; <c>false</c> when the document was deleted meanwhile (the student deleted it or its deck).</summary>
    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await documents.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (ConflictException)
        {
            return false;
        }
    }

    private sealed record ExtractionResult(IReadOnlyList<ChunkText> Chunks, int? PageCount, int CharacterCount);
}
