using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;

namespace StudyForge.Application.ImportExport;

/// <summary>Writes a deck to one file format.</summary>
public interface IDeckExporter
{
    /// <summary>Format written.</summary>
    DeckFileFormat Format { get; }

    /// <summary>Media type of the file.</summary>
    string ContentType { get; }

    /// <summary>File extension without the dot.</summary>
    string Extension { get; }

    /// <summary>Writes the deck and its cards, in the given order.</summary>
    byte[] Export(Deck deck, IReadOnlyList<Card> cards, DateTimeOffset now);
}
