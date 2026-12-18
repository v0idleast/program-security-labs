using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;

namespace StudyForge.Infrastructure.Documents;

/// <summary>Reads TXT/Markdown files and pasted text: decodes the bytes and recovers headings and paragraphs.</summary>
public sealed class PlainTextExtractor : ITextExtractor
{
    public DocumentFileType FileType => DocumentFileType.PlainText;

    public async Task<ExtractedText> ExtractAsync(Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        if (!PlainTextDecoder.TryDecode(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), out var text))
        {
            throw new DocumentExtractionException("The file does not contain readable text. Save it as UTF-8 text and try again.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ExtractedText(PlainTextStructure.Parse(text));
    }
}
