using StudyForge.Application.Cards;

namespace StudyForge.Application.Generation;

/// <summary>A validated card proposed by a generator.</summary>
/// <param name="Content">Content of the card.</param>
/// <param name="Explanation">Optional explanation.</param>
/// <param name="ChunkId">Chunk the card was made from.</param>
public sealed record GeneratedCard(CardContent Content, string? Explanation, Guid ChunkId);
