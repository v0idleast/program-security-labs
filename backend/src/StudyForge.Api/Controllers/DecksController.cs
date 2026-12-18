using Microsoft.AspNetCore.Mvc;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Groups;
using StudyForge.Domain.Cards;

namespace StudyForge.Api.Controllers;

/// <summary>The signed-in student's decks. Decks of other users are reported as 404.</summary>
[ApiController]
[Route("api/decks")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class DecksController(DeckService deckService, CardService cardService, SharedDeckService sharedDeckService) : ControllerBase
{
    /// <summary>Lists the caller's decks, most recently changed first.</summary>
    /// <param name="archived">`true` lists archived decks instead of active ones.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DeckDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<DeckDto>> List([FromQuery] bool archived, CancellationToken cancellationToken) =>
        deckService.ListAsync(archived, cancellationToken);

    /// <summary>Creates a deck.</summary>
    /// <response code="201">Deck created.</response>
    /// <response code="400">Invalid title, subject or tags.</response>
    [HttpPost]
    [ProducesResponseType<DeckDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DeckDto>> Create(SaveDeckRequest request, CancellationToken cancellationToken)
    {
        var deck = await deckService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = deck.Id }, deck);
    }

    /// <summary>Returns one deck with its card counts.</summary>
    /// <response code="404">No such deck of the caller.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<DeckDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DeckDto> Get(Guid id, CancellationToken cancellationToken) =>
        deckService.GetAsync(id, cancellationToken);

    /// <summary>Changes title, subject and tags.</summary>
    /// <response code="400">Invalid values.</response>
    /// <response code="404">No such deck of the caller.</response>
    /// <response code="409">The deck is archived.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<DeckDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<DeckDto> Update(Guid id, SaveDeckRequest request, CancellationToken cancellationToken) =>
        deckService.UpdateAsync(id, request, cancellationToken);

    /// <summary>Deletes a deck and all its cards.</summary>
    /// <response code="204">Deleted.</response>
    /// <response code="404">No such deck of the caller.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await deckService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Archives a deck (read-only, hidden from the default list).</summary>
    /// <response code="404">No such deck of the caller.</response>
    /// <response code="409">Already archived.</response>
    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType<DeckDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<DeckDto> Archive(Guid id, CancellationToken cancellationToken) =>
        deckService.ArchiveAsync(id, cancellationToken);

    /// <summary>Restores an archived deck.</summary>
    /// <response code="404">No such deck of the caller.</response>
    /// <response code="409">The deck is not archived.</response>
    [HttpPost("{id:guid}/unarchive")]
    [ProducesResponseType<DeckDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<DeckDto> Unarchive(Guid id, CancellationToken cancellationToken) =>
        deckService.UnarchiveAsync(id, cancellationToken);

    /// <summary>Copies a deck that is shared with one of the caller's groups into the caller's own decks.</summary>
    /// <remarks>The copy has the accepted cards as new cards and stays independent of the original. Materials are not copied.</remarks>
    /// <response code="201">The copy.</response>
    /// <response code="404">No such deck is shared with the caller.</response>
    /// <response code="409">The caller's own deck, already copied, or no cards to copy.</response>
    [HttpPost("{id:guid}/copy")]
    [ProducesResponseType<DeckDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DeckDto>> Copy(Guid id, CancellationToken cancellationToken)
    {
        var copy = await sharedDeckService.CopyAsync(id, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = copy.Id }, copy);
    }

    /// <summary>Lists the cards of a deck, newest first.</summary>
    /// <param name="id">Deck id.</param>
    /// <param name="status">Only cards in this state (e.g. `Draft`).</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="404">No such deck of the caller.</response>
    [HttpGet("{id:guid}/cards")]
    [ProducesResponseType<IReadOnlyList<CardDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<CardDto>> Cards(Guid id, [FromQuery] CardStatus? status, CancellationToken cancellationToken) =>
        cardService.ListAsync(id, status, cancellationToken);
}
