namespace StudyForge.Application.ImportExport;

/// <summary>Reads a deck from one file format.</summary>
public interface IDeckImporter
{
    /// <summary>Format read.</summary>
    DeckFileFormat Format { get; }

    /// <summary>Reads a file. Records that make no sense are returned as errors; whether cards are valid is decided later.</summary>
    /// <exception cref="DeckFileException">The file as a whole cannot be read.</exception>
    DeckFile Read(byte[] content);
}
