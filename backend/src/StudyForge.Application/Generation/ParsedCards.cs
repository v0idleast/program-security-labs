namespace StudyForge.Application.Generation;

/// <summary>Result of reading a model answer.</summary>
/// <param name="Cards">Usable cards.</param>
/// <param name="Discarded">Cards dropped as malformed or not grounded in the text.</param>
public sealed record ParsedCards(IReadOnlyList<GeneratedCard> Cards, int Discarded);
