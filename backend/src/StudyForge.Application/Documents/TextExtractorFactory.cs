using StudyForge.Domain.Documents;

namespace StudyForge.Application.Documents;

/// <summary>Chooses the <see cref="ITextExtractor"/> for a document format.</summary>
public sealed class TextExtractorFactory
{
    private readonly Dictionary<DocumentFileType, ITextExtractor> _extractors;

    /// <summary>Creates the factory from all registered extractors (one per format).</summary>
    /// <exception cref="ArgumentException">Two extractors claim the same format.</exception>
    public TextExtractorFactory(IEnumerable<ITextExtractor> extractors)
    {
        ArgumentNullException.ThrowIfNull(extractors);
        _extractors = [];
        foreach (var extractor in extractors)
        {
            if (!_extractors.TryAdd(extractor.FileType, extractor))
            {
                throw new ArgumentException($"More than one text extractor is registered for {extractor.FileType}.", nameof(extractors));
            }
        }
    }

    /// <summary>Formats that can be read.</summary>
    public IReadOnlyCollection<DocumentFileType> SupportedFormats => _extractors.Keys;

    /// <summary>Returns the extractor for <paramref name="format"/>.</summary>
    /// <exception cref="NotSupportedException">No extractor is registered for the format.</exception>
    public ITextExtractor For(DocumentFileType format) =>
        _extractors.TryGetValue(format, out var extractor)
            ? extractor
            : throw new NotSupportedException($"No text extractor is registered for {format}.");
}
