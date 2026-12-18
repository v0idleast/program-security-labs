using StudyForge.Domain.Cards;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>One request to a generator.</summary>
/// <param name="Passage">Text to make cards from.</param>
/// <param name="Kinds">Wanted kinds. A language model gets exactly one; rules may mix them.</param>
/// <param name="Count">Wanted number of cards (rules return every candidate they find).</param>
/// <param name="UseAi">Whether the AI model may be used.</param>
/// <param name="Model">AI model to use.</param>
/// <param name="Seed">Makes the answer reproducible.</param>
/// <param name="Variation">How often this text was used before; higher values ask for more variety.</param>
public sealed record CardGenerationRequest(
    Passage Passage, IReadOnlyList<CardKind> Kinds, int Count, bool UseAi, string? Model = null, int Seed = 0, int Variation = 0)
{
    /// <summary>The single kind of a language-model request.</summary>
    public CardKind Kind => Kinds[0];
}
