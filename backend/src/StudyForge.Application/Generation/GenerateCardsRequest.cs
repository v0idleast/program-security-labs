using StudyForge.Domain.Cards;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>Asks for cards from a document.</summary>
/// <param name="Count">How many cards.</param>
/// <param name="Kinds">Which card kinds.</param>
/// <param name="Generator">AI with fallback (<c>Auto</c>) or <c>RuleBased</c>.</param>
/// <param name="Model">One of the approved models; the default one when omitted.</param>
public sealed record GenerateCardsRequest(
    int Count, IReadOnlyList<CardKind>? Kinds, RequestedGenerator Generator = RequestedGenerator.Auto, string? Model = null);
