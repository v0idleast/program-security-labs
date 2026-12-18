namespace StudyForge.Domain.Generation;

/// <summary>A chunk of a document (or a part of an over-long one) inside a <see cref="Passage"/>.</summary>
/// <param name="ChunkId">Chunk the text comes from.</param>
/// <param name="Heading">Heading path of the section, if any.</param>
/// <param name="Text">The text.</param>
public sealed record PassageSection(Guid ChunkId, string? Heading, string Text);
