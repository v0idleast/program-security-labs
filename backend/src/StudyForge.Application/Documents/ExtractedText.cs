using StudyForge.Domain.Documents;

namespace StudyForge.Application.Documents;

/// <summary>Raw result of a text extractor: the structure blocks in reading order, not normalised yet.</summary>
/// <param name="Blocks">Headings and paragraphs in reading order.</param>
/// <param name="PageCount">Number of pages, for formats that have pages.</param>
public sealed record ExtractedText(IReadOnlyList<TextBlock> Blocks, int? PageCount = null);
