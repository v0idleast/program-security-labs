namespace StudyForge.Application.ImportExport;

/// <summary>Contents of an imported file.</summary>
/// <param name="Title">Deck title, if the format has one.</param>
/// <param name="Subject">Subject.</param>
/// <param name="Tags">Tags.</param>
/// <param name="Records">Card records in file order.</param>
public sealed record DeckFile(string? Title, string? Subject, IReadOnlyList<string> Tags, IReadOnlyList<CardRecord> Records)
{
    /// <summary>Most records a file may have.</summary>
    public const int MaxRecords = 2000;

    /// <summary>The error for a file with more records.</summary>
    public static DeckFileException TooMany() =>
        new($"The file has more than {MaxRecords} cards. Split it into several files.");
}
