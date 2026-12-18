using StudyForge.Domain.Common;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Documents;

/// <summary>
/// Lecture material added to a deck (an uploaded PDF/DOCX/TXT file or pasted text). The original
/// bytes stay in file storage under <see cref="StorageKey"/>; the background worker extracts the
/// text and splits it into <see cref="Chunk"/>s, which later feed card generation.
/// </summary>
/// <remarks>
/// <code>
/// Uploaded ─StartExtraction→ Extracting ─CompleteExtraction→ Chunked ─StartGeneration→ Generating ─CompleteGeneration→ Ready
/// Extracting ─Requeue (worker stopped)→ Uploaded          Ready ─StartGeneration→ Generating
/// Generating ─AbortGeneration (failed, cancelled)→ Ready | Chunked
/// Uploaded | Extracting ─Fail→ Failed ─Retry→ Uploaded
/// </code>
/// </remarks>
public sealed class Document : AuditableEntity
{
    /// <summary>Largest accepted upload: 10 MB.</summary>
    public const long MaxSizeBytes = 10 * 1024 * 1024;

    /// <summary>Maximum length of <see cref="FileName"/>.</summary>
    public const int FileNameMaxLength = 255;

    /// <summary>Maximum length of <see cref="ErrorMessage"/>.</summary>
    public const int ErrorMessageMaxLength = 500;

    /// <summary>Maximum length of <see cref="StorageKey"/>.</summary>
    public const int StorageKeyMaxLength = 200;

    private Document()
    {
        FileName = string.Empty;
        StorageKey = string.Empty;
    }

    /// <summary>Deck the material belongs to; the deck's owner owns the document.</summary>
    public Guid DeckId { get; private set; }

    /// <summary>Display name: the sanitised original file name, or the title of pasted text.</summary>
    public string FileName { get; private set; }

    /// <summary>Detected file format (from the content, not only the extension).</summary>
    public DocumentFileType FileType { get; private set; }

    /// <summary>Whether the text was pasted instead of uploaded as a file.</summary>
    public bool IsPasted { get; private set; }

    /// <summary>Size of the stored file in bytes.</summary>
    public long SizeBytes { get; private set; }

    /// <summary>Server-generated key of the original file in file storage (never derived from user input).</summary>
    public string StorageKey { get; private set; }

    /// <summary>Current processing state.</summary>
    public DocumentStatus Status { get; private set; }

    /// <summary>Why processing failed, phrased for the student; set only in <see cref="DocumentStatus.Failed"/>.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Number of pages (PDF only).</summary>
    public int? PageCount { get; private set; }

    /// <summary>Number of characters of extracted, normalised text.</summary>
    public int CharacterCount { get; private set; }

    /// <summary>Number of chunks the text was split into.</summary>
    public int ChunkCount { get; private set; }

    /// <summary>How many times extraction was started since the upload or the last retry.</summary>
    public int ProcessingAttempts { get; private set; }

    /// <summary>When the text was last extracted successfully.</summary>
    public DateTimeOffset? ProcessedAt { get; private set; }

    /// <summary>Whether the background worker is working on the document right now.</summary>
    public bool IsProcessing => Status is DocumentStatus.Extracting or DocumentStatus.Generating;

    /// <summary>Creates a document in state <see cref="DocumentStatus.Uploaded"/>.</summary>
    /// <param name="id">Id chosen by the caller, so the storage key can be derived from it before creation.</param>
    /// <param name="deckId">Deck the document belongs to.</param>
    /// <param name="fileName">Display name (already sanitised).</param>
    /// <param name="format">Detected format.</param>
    /// <param name="isPasted">Whether the text was pasted.</param>
    /// <param name="sizeBytes">Size of the stored file (1 byte … <see cref="MaxSizeBytes"/>).</param>
    /// <param name="storageKey">Key of the stored file.</param>
    /// <param name="now">Current time (UTC).</param>
    /// <exception cref="DomainValidationException">The name is empty or too long, or the size is out of range.</exception>
    public static Document Create(
        Guid id, Guid deckId, string fileName, DocumentFileType format, bool isPasted, long sizeBytes, string storageKey, DateTimeOffset now)
    {
        if (id == Guid.Empty || deckId == Guid.Empty)
        {
            throw new ArgumentException("A document needs an id and a deck.", id == Guid.Empty ? nameof(id) : nameof(deckId));
        }

        if (sizeBytes is <= 0 or > MaxSizeBytes)
        {
            throw new DomainValidationException("file", sizeBytes <= 0 ? "The file is empty." : "The file is larger than 10 MB.");
        }

        var document = new Document
        {
            Id = id,
            DeckId = deckId,
            FileName = Guard.RequiredText(fileName, "fileName", FileNameMaxLength),
            FileType = format,
            IsPasted = isPasted,
            SizeBytes = sizeBytes,
            StorageKey = Guard.RequiredText(storageKey, nameof(storageKey), StorageKeyMaxLength),
            Status = DocumentStatus.Uploaded,
        };
        document.MarkCreated(now);
        return document;
    }

    /// <summary>The worker picks the document up: <c>Uploaded → Extracting</c>; counts the attempt.</summary>
    /// <exception cref="InvalidStateTransitionException">The document is not waiting in the queue.</exception>
    public void StartExtraction(DateTimeOffset now)
    {
        MoveTo(DocumentStatus.Extracting, now, nameof(StartExtraction), DocumentStatus.Uploaded);
        ProcessingAttempts++;
    }

    /// <summary>Text extracted and chunked: <c>Extracting → Chunked</c>.</summary>
    /// <param name="pageCount">Number of pages, if the format has pages.</param>
    /// <param name="characterCount">Characters of normalised text.</param>
    /// <param name="chunkCount">Number of chunks (at least one).</param>
    /// <param name="now">Current time (UTC).</param>
    /// <exception cref="InvalidStateTransitionException">The document is not being extracted.</exception>
    public void CompleteExtraction(int? pageCount, int characterCount, int chunkCount, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkCount, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(characterCount);
        MoveTo(DocumentStatus.Chunked, now, nameof(CompleteExtraction), DocumentStatus.Extracting);
        PageCount = pageCount;
        CharacterCount = characterCount;
        ChunkCount = chunkCount;
        ProcessedAt = now;
    }

    /// <summary>Puts a document whose processing was interrupted (the worker stopped) back in the queue: <c>Extracting → Uploaded</c>.</summary>
    /// <exception cref="InvalidStateTransitionException">The document is not being extracted.</exception>
    public void Requeue(DateTimeOffset now) => MoveTo(DocumentStatus.Uploaded, now, nameof(Requeue), DocumentStatus.Extracting);

    /// <summary>Card generation starts: <c>Chunked | Ready → Generating</c>.</summary>
    /// <exception cref="InvalidStateTransitionException">The text is not chunked yet, or generation is running.</exception>
    public void StartGeneration(DateTimeOffset now) =>
        MoveTo(DocumentStatus.Generating, now, nameof(StartGeneration), DocumentStatus.Chunked, DocumentStatus.Ready);

    /// <summary>Card generation finished: <c>Generating → Ready</c>.</summary>
    /// <exception cref="InvalidStateTransitionException">No generation is running.</exception>
    public void CompleteGeneration(DateTimeOffset now) =>
        MoveTo(DocumentStatus.Ready, now, nameof(CompleteGeneration), DocumentStatus.Generating);

    /// <summary>
    /// Card generation ended without completing: <c>Generating → Ready</c> when the document already has generated
    /// cards, else <c>→ Chunked</c>. It never ends in <see cref="DocumentStatus.Failed"/>, because a retry from there
    /// extracts the text again and the cards would lose the chunks they point to.
    /// </summary>
    /// <exception cref="InvalidStateTransitionException">No generation is running.</exception>
    public void AbortGeneration(bool hasGeneratedCards, DateTimeOffset now) =>
        MoveTo(hasGeneratedCards ? DocumentStatus.Ready : DocumentStatus.Chunked, now, nameof(AbortGeneration), DocumentStatus.Generating);

    /// <summary>Text extraction failed: <c>Uploaded | Extracting → Failed</c>.</summary>
    /// <param name="message">Reason shown to the student (shortened to <see cref="ErrorMessageMaxLength"/>).</param>
    /// <param name="now">Current time (UTC).</param>
    /// <exception cref="InvalidStateTransitionException">The document is not queued or being extracted.</exception>
    public void Fail(string message, DateTimeOffset now)
    {
        MoveTo(DocumentStatus.Failed, now, nameof(Fail), DocumentStatus.Uploaded, DocumentStatus.Extracting);
        var text = string.IsNullOrWhiteSpace(message) ? "Processing failed." : message.Trim();
        ErrorMessage = text.Length <= ErrorMessageMaxLength ? text : text[..(ErrorMessageMaxLength - 1)] + "…";
    }

    /// <summary>The student asks to process a failed document again: <c>Failed → Uploaded</c>; resets the attempt counter.</summary>
    /// <exception cref="InvalidStateTransitionException">The document has not failed.</exception>
    public void Retry(DateTimeOffset now)
    {
        MoveTo(DocumentStatus.Uploaded, now, nameof(Retry), DocumentStatus.Failed);
        ProcessingAttempts = 0;
    }

    private void MoveTo(DocumentStatus target, DateTimeOffset now, string action, params DocumentStatus[] allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
        {
            throw new InvalidStateTransitionException(nameof(Document), Status.ToString(), action);
        }

        Status = target;
        if (target != DocumentStatus.Failed)
        {
            ErrorMessage = null;
        }

        Touch(now);
    }
}
