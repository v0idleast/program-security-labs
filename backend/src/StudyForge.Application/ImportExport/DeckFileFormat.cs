namespace StudyForge.Application.ImportExport;

/// <summary>File formats a deck can be exported to and imported from.</summary>
public enum DeckFileFormat
{
    /// <summary>StudyForge's own format: deck details and cards.</summary>
    Json,

    /// <summary>Table for spreadsheet programs: cards only.</summary>
    Csv,
}
