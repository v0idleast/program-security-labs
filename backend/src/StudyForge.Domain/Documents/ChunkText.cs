namespace StudyForge.Domain.Documents;

/// <summary>Content of one chunk produced by <see cref="TextChunker"/>, before it is stored as a <see cref="Chunk"/>.</summary>
/// <param name="Heading">Section path such as <c>Cells › Membrane</c>, or <c>null</c> before the first heading.</param>
/// <param name="Text">Paragraphs of the chunk separated by blank lines.</param>
/// <param name="TokenEstimate">Approximate number of model tokens in <paramref name="Text"/>.</param>
public sealed record ChunkText(string? Heading, string Text, int TokenEstimate);
