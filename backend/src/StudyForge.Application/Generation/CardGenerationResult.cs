using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>What a generator delivered.</summary>
/// <param name="Cards">Valid cards, not yet checked for duplicates.</param>
/// <param name="Provider">What wrote them.</param>
/// <param name="Model">AI model, if any.</param>
/// <param name="Discarded">Cards dropped as invalid.</param>
/// <param name="InputTokens">Prompt tokens used.</param>
/// <param name="OutputTokens">Answer tokens used.</param>
/// <param name="Failure">Why rules replaced the AI, if they did.</param>
public sealed record CardGenerationResult(
    IReadOnlyList<GeneratedCard> Cards,
    GenerationProvider Provider,
    string? Model = null,
    int Discarded = 0,
    int InputTokens = 0,
    int OutputTokens = 0,
    CardGenerationException? Failure = null);
