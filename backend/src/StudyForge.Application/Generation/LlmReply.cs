namespace StudyForge.Application.Generation;

/// <summary>Raw answer of a language model.</summary>
/// <param name="Text">Answer text.</param>
/// <param name="IsTruncated">Whether the answer was cut off.</param>
/// <param name="InputTokens">Prompt tokens.</param>
/// <param name="OutputTokens">Answer tokens.</param>
public sealed record LlmReply(string Text, bool IsTruncated, int InputTokens, int OutputTokens);
