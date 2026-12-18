namespace StudyForge.Application.ImportExport;

/// <summary>A row of a CSV file.</summary>
/// <param name="Number">Its number as spreadsheet programs count, starting at 1.</param>
/// <param name="Values">Its values.</param>
internal sealed record CsvRow(int Number, IReadOnlyList<string> Values);
