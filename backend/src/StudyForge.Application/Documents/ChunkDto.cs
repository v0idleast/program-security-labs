using StudyForge.Domain.Documents;

namespace StudyForge.Application.Documents;

/// <summary>A chunk of extracted text as returned by the API.</summary>
/// <param name="Id">Chunk id.</param>
/// <param name="Order">Position in the document, from 0.</param>
/// <param name="Heading">Heading path of the section, if any.</param>
/// <param name="Text">Text of the chunk; paragraphs separated by blank lines.</param>
/// <param name="TokenEstimate">Approximate token count.</param>
public sealed record ChunkDto(Guid Id, int Order, string? Heading, string Text, int TokenEstimate)
{
    /// <summary>Maps a chunk.</summary>
    public static ChunkDto From(Chunk chunk) => new(chunk.Id, chunk.Order, chunk.Heading, chunk.Text, chunk.TokenEstimate);
}
