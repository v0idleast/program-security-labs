using StudyForge.Domain.Cards;

namespace StudyForge.Application.ImportExport;

/// <summary>One of the first cards of a file, so that wrongly read letters are noticed before importing.</summary>
/// <param name="Kind">Card kind.</param>
/// <param name="Front">Front side.</param>
/// <param name="Back">Back side.</param>
public sealed record ImportPreviewDto(CardKind Kind, string Front, string Back);
