namespace StudyForge.Application.Cards;

/// <summary>Outcome of a bulk accept.</summary>
/// <param name="Accepted">Number of drafts that became <c>New</c>.</param>
public sealed record BulkAcceptResult(int Accepted);
