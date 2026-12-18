namespace StudyForge.Application.ImportExport;

/// <summary>A file as a whole cannot be imported; the message is meant for the student.</summary>
public sealed class DeckFileException : Exception
{
    /// <summary>Creates the exception.</summary>
    public DeckFileException(string message)
        : base(message)
    {
    }
}
