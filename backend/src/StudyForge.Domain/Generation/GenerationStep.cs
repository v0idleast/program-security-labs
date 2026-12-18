using StudyForge.Domain.Cards;

namespace StudyForge.Domain.Generation;

/// <summary>One model request of a <see cref="GenerationPlan"/>.</summary>
/// <param name="PassageIndex">Passage to read.</param>
/// <param name="Kind">The single card kind to ask for.</param>
/// <param name="Count">How many cards to ask for.</param>
/// <param name="Repeat">How often this passage and kind were already used earlier in the plan.</param>
public sealed record GenerationStep(int PassageIndex, CardKind Kind, int Count, int Repeat);
