using Microsoft.AspNetCore.Mvc;
using StudyForge.Application.Generation;

namespace StudyForge.Api.Controllers;

/// <summary>
/// Card generation from the signed-in student's study materials. Jobs run in the background; poll the job until it
/// is `Succeeded`, `FallbackUsed`, `Failed` or `Cancelled`. Generated cards are drafts until the student accepts them.
/// </summary>
[ApiController]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class GenerationController(GenerationService generationService) : ControllerBase
{
    /// <summary>Starts generating cards from a document whose text is ready.</summary>
    /// <remarks>`generator` is `Auto` (AI model, rules as the fallback) or `RuleBased`; `model` is one of the models in `GET /api/ai/status`.</remarks>
    /// <response code="202">Queued; poll `GET /api/generation-jobs/{id}`.</response>
    /// <response code="400">Invalid count, kinds or model.</response>
    /// <response code="404">No such document of the caller.</response>
    /// <response code="409">The caller already has an active job, the text is not ready, or the deck is archived.</response>
    [HttpPost("api/documents/{documentId:guid}/generate")]
    [ProducesResponseType<GenerationJobDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GenerationJobDto>> Start(Guid documentId, GenerateCardsRequest request, CancellationToken cancellationToken)
    {
        var job = await generationService.StartAsync(documentId, request, cancellationToken);
        return AcceptedAtAction(nameof(Get), new { id = job.Id }, job);
    }

    /// <summary>Returns a job with its progress.</summary>
    /// <response code="404">No such job of the caller.</response>
    [HttpGet("api/generation-jobs/{id:guid}")]
    [ProducesResponseType<GenerationJobDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<GenerationJobDto> Get(Guid id, CancellationToken cancellationToken) =>
        generationService.GetAsync(id, cancellationToken);

    /// <summary>Cancels a waiting or running job; drafts made so far are kept.</summary>
    /// <response code="404">No such job of the caller.</response>
    /// <response code="409">The job has already finished.</response>
    [HttpPost("api/generation-jobs/{id:guid}/cancel")]
    [ProducesResponseType<GenerationJobDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<GenerationJobDto> Cancel(Guid id, CancellationToken cancellationToken) =>
        generationService.CancelAsync(id, cancellationToken);

    /// <summary>Returns the newest job of every material of a deck.</summary>
    /// <response code="404">No such deck of the caller.</response>
    [HttpGet("api/decks/{deckId:guid}/generation-jobs")]
    [ProducesResponseType<IReadOnlyList<GenerationJobDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<GenerationJobDto>> ListByDeck(Guid deckId, CancellationToken cancellationToken) =>
        generationService.ListByDeckAsync(deckId, cancellationToken);

    /// <summary>Tells whether AI can be used right now, with which models, and the caller's daily limit.</summary>
    [HttpGet("api/ai/status")]
    [ProducesResponseType<AiStatusDto>(StatusCodes.Status200OK)]
    public Task<AiStatusDto> Status(CancellationToken cancellationToken) => generationService.GetStatusAsync(cancellationToken);
}
