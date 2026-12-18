namespace StudyForge.Application.Generation;

/// <summary>Whether the AI can be used right now.</summary>
/// <param name="IsAvailable">Whether at least one model is ready.</param>
/// <param name="Reason">Why not, phrased for the student.</param>
/// <param name="Models">The approved models.</param>
public sealed record AiAvailability(bool IsAvailable, string? Reason, IReadOnlyList<AiModelInfo> Models);
