namespace StudyForge.Application.Statistics;

/// <summary>Reviews of the cards made from one section of a material.</summary>
public sealed record SectionGradesRow(Guid DeckId, string DeckTitle, string FileName, string? Heading, int Reviews, int Remembered, int GradeSum);
