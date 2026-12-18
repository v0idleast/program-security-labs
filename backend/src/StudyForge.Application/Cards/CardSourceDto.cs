namespace StudyForge.Application.Cards;

/// <summary>The lecture text a generated card was made from.</summary>
/// <param name="DocumentId">Document.</param>
/// <param name="DocumentName">Display name of the document.</param>
/// <param name="ChunkId">Section.</param>
/// <param name="Order">Position of the section in the document, from 0.</param>
/// <param name="Heading">Heading path of the section, if any.</param>
/// <param name="Text">Text of the section.</param>
public sealed record CardSourceDto(Guid DocumentId, string DocumentName, Guid ChunkId, int Order, string? Heading, string Text);
