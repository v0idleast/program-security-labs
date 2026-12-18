namespace StudyForge.Application.Reviews;

/// <summary>Body of <c>POST /api/reviews</c>.</summary>
/// <param name="CardId">Reviewed card.</param>
/// <param name="Grade">SM-2 grade 0–5 (buttons: Again 1, Hard 3, Good 4, Easy 5).</param>
/// <param name="ElapsedMs">Time the student needed, in milliseconds.</param>
/// <param name="TimeZone">IANA time zone of the student, which decides what "today" is; UTC when missing.</param>
public sealed record SubmitReviewRequest(Guid CardId, int Grade, int ElapsedMs, string? TimeZone = null);
