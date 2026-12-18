namespace StudyForge.Application.ImportExport;

/// <summary>A record that cannot be imported.</summary>
/// <param name="Position">Where it is, e.g. "Row 5".</param>
/// <param name="Message">What is wrong with it.</param>
public sealed record ImportProblemDto(string Position, string Message);
