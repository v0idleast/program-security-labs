using StudyForge.Domain.Documents;

namespace StudyForge.Application.Documents;

/// <summary>A document (study material) as returned by the API; polled for its processing status.</summary>
/// <param name="Id">Document id.</param>
/// <param name="DeckId">Deck the material belongs to.</param>
/// <param name="FileName">Display name (sanitised file name or pasted-text title).</param>
/// <param name="FileType">Detected format.</param>
/// <param name="IsPasted">Whether the text was pasted.</param>
/// <param name="SizeBytes">Size of the stored file.</param>
/// <param name="Status">Processing state.</param>
/// <param name="ErrorMessage">Why processing failed (only when <paramref name="Status"/> is Failed).</param>
/// <param name="PageCount">Number of pages (PDF only).</param>
/// <param name="CharacterCount">Characters of extracted text.</param>
/// <param name="ChunkCount">Number of chunks.</param>
/// <param name="CreatedAt">Upload time (UTC).</param>
/// <param name="UpdatedAt">Last status change (UTC).</param>
/// <param name="ProcessedAt">When the text was extracted (UTC).</param>
public sealed record DocumentDto(
    Guid Id,
    Guid DeckId,
    string FileName,
    DocumentFileType FileType,
    bool IsPasted,
    long SizeBytes,
    DocumentStatus Status,
    string? ErrorMessage,
    int? PageCount,
    int CharacterCount,
    int ChunkCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ProcessedAt)
{
    /// <summary>Maps a document.</summary>
    public static DocumentDto From(Document document) => new(
        document.Id,
        document.DeckId,
        document.FileName,
        document.FileType,
        document.IsPasted,
        document.SizeBytes,
        document.Status,
        document.ErrorMessage,
        document.PageCount,
        document.CharacterCount,
        document.ChunkCount,
        document.CreatedAt,
        document.UpdatedAt,
        document.ProcessedAt);
}
