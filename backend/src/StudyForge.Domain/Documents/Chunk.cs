using StudyForge.Domain.Common;

namespace StudyForge.Domain.Documents;

/// <summary>
/// A section of a document's text, small enough for one card-generation request. Generated cards
/// point back to their chunk so the student can compare a card with its source.
/// </summary>
public sealed class Chunk : Entity
{
    private Chunk()
    {
        Text = string.Empty;
    }

    /// <summary>Document the chunk was cut from.</summary>
    public Guid DocumentId { get; private set; }

    /// <summary>Position in the document, starting at 0.</summary>
    public int Order { get; private set; }

    /// <summary>Heading path of the section, e.g. <c>Cells › Membrane</c>; <c>null</c> before the first heading.</summary>
    public string? Heading { get; private set; }

    /// <summary>Normalised text; paragraphs are separated by blank lines.</summary>
    public string Text { get; private set; }

    /// <summary>Approximate number of model tokens in <see cref="Text"/>.</summary>
    public int TokenEstimate { get; private set; }

    /// <summary>Creates the chunk at position <paramref name="order"/> of a document.</summary>
    public static Chunk Create(Guid documentId, int order, ChunkText content)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("A chunk must belong to a document.", nameof(documentId));
        }

        if (string.IsNullOrWhiteSpace(content.Text))
        {
            throw new ArgumentException("A chunk must contain text.", nameof(content));
        }

        return new Chunk
        {
            DocumentId = documentId,
            Order = order,
            Heading = content.Heading,
            Text = content.Text,
            TokenEstimate = content.TokenEstimate,
        };
    }
}
