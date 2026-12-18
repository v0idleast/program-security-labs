using System.Globalization;
using System.Text;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Application.Decks;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Application.Documents;

/// <summary>
/// Study-material use cases for the signed-in student: upload a file or paste text into a deck,
/// follow its processing, read the extracted chunks, retry and delete. Documents are visible only
/// through their deck, so another student's document is reported as not found.
/// </summary>
public sealed class DocumentService(
    IDeckRepository decks,
    IDocumentRepository documents,
    IChunkRepository chunks,
    IFileStorage storage,
    IDocumentProcessingQueue queue,
    DocumentSettings settings,
    AuditTrail audit,
    ICurrentUser currentUser,
    IClock clock)
{
    /// <summary>Returns the materials of one of the caller's decks, newest first.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    public async Task<IReadOnlyList<DocumentDto>> ListAsync(Guid deckId, CancellationToken cancellationToken)
    {
        var deck = await DeckService.GetOwnedAsync(decks, currentUser.UserId, deckId, cancellationToken);
        var list = await documents.ListByDeckAsync(deck.Id, cancellationToken);
        return [.. list.OrderByDescending(d => d.CreatedAt).Select(DocumentDto.From)];
    }

    /// <summary>Returns one document of the caller (used to poll the processing status).</summary>
    /// <exception cref="EntityNotFoundException">No such document of the caller.</exception>
    public async Task<DocumentDto> GetAsync(Guid documentId, CancellationToken cancellationToken) =>
        DocumentDto.From((await GetOwnedAsync(documentId, cancellationToken)).Document);

    /// <summary>Returns the chunks of a document in order (empty until the text is extracted).</summary>
    /// <exception cref="EntityNotFoundException">No such document of the caller.</exception>
    public async Task<IReadOnlyList<ChunkDto>> ListChunksAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var (document, _) = await GetOwnedAsync(documentId, cancellationToken);
        var list = await chunks.ListByDocumentAsync(document.Id, cancellationToken);
        return [.. list.OrderBy(c => c.Order).Select(ChunkDto.From)];
    }

    /// <summary>
    /// Validates an uploaded file (size, extension and content), stores it and queues it for processing.
    /// </summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is archived.</exception>
    /// <exception cref="RequestValidationException">Empty, too large, unsupported or not matching its extension.</exception>
    public async Task<DocumentDto> UploadAsync(Guid deckId, UploadedFile file, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        var deck = await GetWritableDeckAsync(deckId, cancellationToken);
        if (file.Length > Document.MaxSizeBytes)
        {
            throw Invalid("file", TooLargeMessage);
        }

        var content = await ReadLimitedAsync(file.Content, cancellationToken);
        if (content.Length == 0)
        {
            throw Invalid("file", "The file is empty.");
        }

        var fileName = FileNameSanitizer.Sanitize(file.FileName);
        var format = DocumentFormatDetector.Detect(fileName, content);
        return await StoreAsync(deck, fileName, format, isPasted: false, content, cancellationToken);
    }

    /// <summary>Stores pasted text as a UTF-8 text document and queues it for processing.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is archived.</exception>
    /// <exception cref="RequestValidationException">The text is too short or too long.</exception>
    public async Task<DocumentDto> PasteAsync(Guid deckId, PasteTextRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var deck = await GetWritableDeckAsync(deckId, cancellationToken);
        var text = request.Text?.Trim() ?? string.Empty;
        if (text.Length is < PasteTextRequest.MinLength or > PasteTextRequest.MaxLength)
        {
            throw Invalid("text", $"Paste between {PasteTextRequest.MinLength} and {PasteTextRequest.MaxLength.ToString("N0", CultureInfo.InvariantCulture)} characters of text.");
        }

        var title = FileNameSanitizer.Sanitize(request.Title, fallback: "Pasted text");
        return await StoreAsync(deck, title, DocumentFileType.PlainText, isPasted: true, Encoding.UTF8.GetBytes(text), cancellationToken);
    }

    /// <summary>Queues a failed document for processing again.</summary>
    /// <exception cref="EntityNotFoundException">No such document of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The document has not failed, or the deck is archived.</exception>
    public async Task<DocumentDto> RetryAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var (document, deck) = await GetOwnedAsync(documentId, cancellationToken);
        deck.EnsureMaterialsCanBeChanged();
        document.Retry(clock.UtcNow);
        await documents.SaveChangesAsync(cancellationToken);
        queue.Enqueue(document.Id);
        return DocumentDto.From(document);
    }

    /// <summary>Deletes a document, its chunks and its stored file.</summary>
    /// <exception cref="EntityNotFoundException">No such document of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is archived.</exception>
    /// <exception cref="ConflictException">The document is being processed right now.</exception>
    public async Task DeleteAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var (document, deck) = await GetOwnedAsync(documentId, cancellationToken);
        deck.EnsureMaterialsCanBeChanged();
        if (document.IsProcessing)
        {
            throw new ConflictException(document.Status == DocumentStatus.Generating
                ? "Cards are being generated from this material. Cancel the generation first."
                : "This material is being processed right now. Try again in a moment.");
        }

        documents.Remove(document);
        audit.Record(currentUser.UserId, AuditAction.DeleteDocument, AuditTarget.Document, document.Id);
        await documents.SaveChangesAsync(cancellationToken);
        // The row goes first: if deleting the file fails, an orphaned file is harmless, a row without its file is not.
        await storage.DeleteAsync(document.StorageKey, CancellationToken.None);
    }

    /// <summary>Message for files over the size limit.</summary>
    public const string TooLargeMessage = "The file is larger than 10 MB.";

    /// <summary>Storage key of a document: owner folder plus document id; the extension comes from the detected format.</summary>
    public static string StorageKeyFor(Guid ownerId, Guid documentId, DocumentFileType format) =>
        $"{ownerId:N}/{documentId:N}.{format switch { DocumentFileType.Pdf => "pdf", DocumentFileType.Docx => "docx", _ => "txt" }}";

    private async Task<DocumentDto> StoreAsync(
        Deck deck, string fileName, DocumentFileType format, bool isPasted, byte[] content, CancellationToken cancellationToken)
    {
        if (await documents.SumSizeAsync(deck.OwnerId, cancellationToken) + content.Length > settings.MaxStorageBytesPerStudent)
        {
            throw Invalid(isPasted ? "text" : "file", $"Your materials would take more than {settings.MaxStorageMbPerStudent} MB. Delete some you no longer need.");
        }

        var id = Guid.NewGuid();
        var key = StorageKeyFor(deck.OwnerId, id, format);
        var document = Document.Create(id, deck.Id, fileName, format, isPasted, content.Length, key, clock.UtcNow);

        await storage.SaveAsync(key, new MemoryStream(content, writable: false), cancellationToken);
        documents.Add(document);
        try
        {
            await documents.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await storage.DeleteAsync(key, CancellationToken.None);
            throw;
        }

        queue.Enqueue(document.Id);
        return DocumentDto.From(document);
    }

    private async Task<Deck> GetWritableDeckAsync(Guid deckId, CancellationToken cancellationToken)
    {
        var deck = await DeckService.GetOwnedAsync(decks, currentUser.UserId, deckId, cancellationToken);
        deck.EnsureMaterialsCanBeChanged();
        return deck;
    }

    private async Task<(Document Document, Deck Deck)> GetOwnedAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var document = await documents.FindByIdAsync(documentId, cancellationToken);
        var deck = document is null ? null : await decks.FindByIdAsync(document.DeckId, cancellationToken);
        return document is not null && deck is not null && deck.IsOwnedBy(currentUser.UserId)
            ? (document, deck)
            : throw new EntityNotFoundException(nameof(Document), documentId);
    }

    /// <summary>Reads the whole stream but never more than the size limit, whatever the request claimed.</summary>
    private static async Task<byte[]> ReadLimitedAsync(Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > Document.MaxSizeBytes)
            {
                throw Invalid("file", TooLargeMessage);
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static RequestValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
