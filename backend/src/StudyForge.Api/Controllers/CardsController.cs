using Microsoft.AspNetCore.Mvc;
using StudyForge.Application.Cards;

namespace StudyForge.Api.Controllers;

/// <summary>
/// Cards of the signed-in student's decks: manual creation, editing and lifecycle transitions.
/// Cards of other users are reported as 404; cards of archived decks are read-only (409).
/// </summary>
[ApiController]
[Route("api/cards")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class CardsController(CardService cardService) : ControllerBase
{
    /// <summary>Adds a hand-written card (status `New`) to a deck.</summary>
    /// <remarks>`content.kind` selects the card type: `Basic`, `Cloze` or `MultipleChoice`.</remarks>
    /// <response code="201">Card created.</response>
    /// <response code="400">Invalid content.</response>
    /// <response code="404">No such deck of the caller.</response>
    /// <response code="409">The deck is archived.</response>
    [HttpPost]
    [ProducesResponseType<CardDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CardDto>> Create(CreateCardRequest request, CancellationToken cancellationToken)
    {
        var card = await cardService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = card.Id }, card);
    }

    /// <summary>Returns one card.</summary>
    /// <response code="404">No such card of the caller.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<CardDto> Get(Guid id, CancellationToken cancellationToken) =>
        cardService.GetAsync(id, cancellationToken);

    /// <summary>Returns the lecture text a generated card was made from.</summary>
    /// <response code="404">No such card of the caller, or its source was deleted.</response>
    [HttpGet("{id:guid}/source")]
    [ProducesResponseType<CardSourceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<CardSourceDto> Source(Guid id, CancellationToken cancellationToken) =>
        cardService.GetSourceAsync(id, cancellationToken);

    /// <summary>Replaces the content of a card; the kind cannot change and the state is kept.</summary>
    /// <response code="400">Invalid content or a different kind.</response>
    /// <response code="404">No such card of the caller.</response>
    /// <response code="409">The card is rejected or its deck is archived.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<CardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<CardDto> Update(Guid id, UpdateCardRequest request, CancellationToken cancellationToken) =>
        cardService.UpdateAsync(id, request, cancellationToken);

    /// <summary>Deletes a card.</summary>
    /// <response code="204">Deleted.</response>
    /// <response code="404">No such card of the caller.</response>
    /// <response code="409">The deck is archived.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await cardService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Accepts a draft (`Draft → New`).</summary>
    /// <response code="409">The card is not a draft, or its deck is archived.</response>
    [HttpPost("{id:guid}/accept")]
    [ProducesResponseType<CardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<CardDto> Accept(Guid id, CancellationToken cancellationToken) =>
        cardService.AcceptAsync(id, cancellationToken);

    /// <summary>Rejects a draft (`Draft → Rejected`).</summary>
    /// <response code="409">The card is not a draft, or its deck is archived.</response>
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<CardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<CardDto> Reject(Guid id, CancellationToken cancellationToken) =>
        cardService.RejectAsync(id, cancellationToken);

    /// <summary>Excludes a card from reviews.</summary>
    /// <response code="409">The card is a draft, rejected or already suspended.</response>
    [HttpPost("{id:guid}/suspend")]
    [ProducesResponseType<CardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<CardDto> Suspend(Guid id, CancellationToken cancellationToken) =>
        cardService.SuspendAsync(id, cancellationToken);

    /// <summary>Returns a suspended card to the state it had before.</summary>
    /// <response code="409">The card is not suspended.</response>
    [HttpPost("{id:guid}/unsuspend")]
    [ProducesResponseType<CardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<CardDto> Unsuspend(Guid id, CancellationToken cancellationToken) =>
        cardService.UnsuspendAsync(id, cancellationToken);

    /// <summary>Accepts several drafts of a deck (all of them when `cardIds` is omitted).</summary>
    /// <response code="404">No such deck of the caller.</response>
    /// <response code="409">The deck is archived.</response>
    [HttpPost("bulk-accept")]
    [ProducesResponseType<BulkAcceptResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<BulkAcceptResult> BulkAccept(BulkAcceptRequest request, CancellationToken cancellationToken) =>
        cardService.BulkAcceptAsync(request, cancellationToken);
}
