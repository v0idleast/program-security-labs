using Microsoft.AspNetCore.Mvc;
using StudyForge.Application.Reviews;

namespace StudyForge.Api.Controllers;

/// <summary>
/// Spaced-repetition review sessions of the signed-in student: the queue of cards due today and
/// grading a card. Only the caller's reviewable cards (New, Learning, Mature) in active decks take part.
/// </summary>
[ApiController]
[Route("api/reviews")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class ReviewsController(ReviewService reviewService) : ControllerBase
{
    /// <summary>Returns the cards to review now: due cards first, then new cards up to the daily limit.</summary>
    /// <param name="deckId">Only cards of this deck; all decks when omitted.</param>
    /// <param name="timeZone">IANA time zone that decides what "today" is, e.g. Europe/Kyiv (default UTC).</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="400">Unknown time zone.</response>
    /// <response code="404">`deckId` is not a deck of the caller.</response>
    [HttpGet("due")]
    [ProducesResponseType<ReviewQueueDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ReviewQueueDto> Due([FromQuery] Guid? deckId, [FromQuery] string? timeZone, CancellationToken cancellationToken) =>
        reviewService.GetQueueAsync(deckId, timeZone, cancellationToken);

    /// <summary>Grades a due card and reschedules it.</summary>
    /// <remarks>Grades: 0–5 (the review screen sends Again = 1, Hard = 3, Good = 4, Easy = 5).</remarks>
    /// <response code="200">Review recorded; the body holds the new schedule.</response>
    /// <response code="400">Grade outside 0–5 or unknown time zone.</response>
    /// <response code="404">No such card of the caller.</response>
    /// <response code="409">The card is not due (already reviewed), not reviewable (draft, rejected,
    /// suspended), its deck is archived, or the daily new-card limit is reached.</response>
    [HttpPost]
    [ProducesResponseType<ReviewResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ReviewResultDto> Submit(SubmitReviewRequest request, CancellationToken cancellationToken) =>
        reviewService.SubmitAsync(request, cancellationToken);
}
