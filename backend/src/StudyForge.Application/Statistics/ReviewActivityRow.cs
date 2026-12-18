namespace StudyForge.Application.Statistics;

/// <summary>Reviews of one 15-minute slot, deck and grade, counted by the database.</summary>
/// <param name="SlotStart">
/// Start of the slot (UTC). Every time-zone offset is a multiple of 15 minutes, so a slot always lies within one local day.
/// </param>
/// <param name="DeckId">Deck of the reviewed cards; <c>null</c> when the deck was deleted later.</param>
/// <param name="Grade">Grade 0–5.</param>
/// <param name="Count">Number of reviews.</param>
/// <param name="ElapsedMs">Total answer time.</param>
public sealed record ReviewActivityRow(DateTimeOffset SlotStart, Guid? DeckId, int Grade, int Count, long ElapsedMs);
