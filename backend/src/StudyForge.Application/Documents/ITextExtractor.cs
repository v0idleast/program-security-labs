using StudyForge.Domain.Documents;

namespace StudyForge.Application.Documents;

/// <summary>
/// Strategy that reads the text and its structure (headings, paragraphs) out of one file format.
/// Implementations: PDF, DOCX and plain text; <see cref="TextExtractorFactory"/> picks one by format.
/// </summary>
public interface ITextExtractor
{
    /// <summary>The format this extractor reads.</summary>
    DocumentFileType FileType { get; }

    /// <summary>Extracts headings and paragraphs from <paramref name="content"/> (a seekable stream).</summary>
    /// <exception cref="DocumentExtractionException">The file is damaged, encrypted, scanned, too long or has no text.</exception>
    /// <exception cref="OperationCanceledException">Cancelled (shutdown or processing timeout).</exception>
    Task<ExtractedText> ExtractAsync(Stream content, CancellationToken cancellationToken);
}
