namespace StudyForge.Application.ImportExport;

/// <summary>Columns of CSV deck files.</summary>
internal static class CsvColumns
{
    public const string Kind = "kind";
    public const string Question = "question";
    public const string Answer = "answer";
    public const string Correct = "correct";
    public const string Explanation = "explanation";
    public const string Status = "status";
    public const string Origin = "origin";
    public const string Provider = "provider";
    public const string Model = "model";

    /// <summary>Columns option1 … option6.</summary>
    public static readonly string[] Options =
        [.. Enumerable.Range(1, Domain.Cards.MultipleChoiceCard.MaxOptions).Select(i => $"option{i}")];

    /// <summary>All columns in the order they are written.</summary>
    public static readonly string[] All = [Kind, Question, Answer, .. Options, Correct, Explanation, Status, Origin, Provider, Model];
}
