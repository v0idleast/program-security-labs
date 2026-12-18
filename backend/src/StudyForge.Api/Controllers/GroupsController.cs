using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StudyForge.Api.Auth;
using StudyForge.Application.Groups;

namespace StudyForge.Api.Controllers;

/// <summary>Study groups of the signed-in student. A group the caller does not belong to is reported as 404.</summary>
[ApiController]
[Route("api/groups")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class GroupsController(GroupService groupService, SharedDeckService sharedDeckService) : ControllerBase
{
    /// <summary>Lists the caller's groups.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<GroupSummaryDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<GroupSummaryDto>> List(CancellationToken cancellationToken) => groupService.ListAsync(cancellationToken);

    /// <summary>Creates a group owned by the caller.</summary>
    /// <response code="400">Invalid name.</response>
    [HttpPost]
    [ProducesResponseType<GroupDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GroupDto>> Create(SaveGroupRequest request, CancellationToken cancellationToken)
    {
        var group = await groupService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = group.Id }, group);
    }

    /// <summary>Joins a group with a code from its owner.</summary>
    /// <response code="400">No group has this code.</response>
    /// <response code="409">Already a member, or the group is full.</response>
    /// <response code="429">Too many attempts.</response>
    [HttpPost("join")]
    [EnableRateLimiting(AuthenticationSetup.JoinGroupRateLimitPolicy)]
    [ProducesResponseType<GroupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public Task<GroupDto> Join(JoinGroupRequest request, CancellationToken cancellationToken) => groupService.JoinAsync(request, cancellationToken);

    /// <summary>Returns a group with its members and shared decks; the join code is included for the owner only.</summary>
    /// <response code="404">No such group of the caller.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<GroupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<GroupDto> Get(Guid id, CancellationToken cancellationToken) => groupService.GetAsync(id, cancellationToken);

    /// <summary>Renames a group (owner).</summary>
    /// <response code="400">Invalid name.</response>
    /// <response code="403">The caller is not the owner.</response>
    /// <response code="404">No such group of the caller.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<GroupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<GroupDto> Rename(Guid id, SaveGroupRequest request, CancellationToken cancellationToken) =>
        groupService.RenameAsync(id, request, cancellationToken);

    /// <summary>Deletes a group (owner). Decks and copies stay with their owners.</summary>
    /// <response code="403">The caller is not the owner.</response>
    /// <response code="404">No such group of the caller.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await groupService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Replaces the join code (owner); the old one stops working.</summary>
    /// <response code="403">The caller is not the owner.</response>
    /// <response code="404">No such group of the caller.</response>
    [HttpPost("{id:guid}/join-code")]
    [ProducesResponseType<GroupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<GroupDto> ReplaceJoinCode(Guid id, CancellationToken cancellationToken) =>
        groupService.ReplaceJoinCodeAsync(id, cancellationToken);

    /// <summary>The caller leaves the group; the decks they shared there are no longer shared.</summary>
    /// <response code="404">No such group of the caller.</response>
    /// <response code="409">The owner cannot leave.</response>
    [HttpPost("{id:guid}/leave")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Leave(Guid id, CancellationToken cancellationToken)
    {
        await groupService.LeaveAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Removes a member (owner). Their shares end and the join code changes.</summary>
    /// <response code="403">The caller is not the owner.</response>
    /// <response code="404">No such group of the caller, or no such member.</response>
    /// <response code="409">The owner cannot be removed.</response>
    [HttpDelete("{id:guid}/members/{userId:guid}")]
    [ProducesResponseType<GroupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<GroupDto> RemoveMember(Guid id, Guid userId, CancellationToken cancellationToken) =>
        groupService.RemoveMemberAsync(id, userId, cancellationToken);

    /// <summary>Shares one of the caller's own active decks with the group.</summary>
    /// <response code="404">No such group or deck of the caller.</response>
    /// <response code="409">The deck is archived or already shared here.</response>
    [HttpPost("{id:guid}/decks")]
    [ProducesResponseType<GroupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<GroupDto> ShareDeck(Guid id, ShareDeckRequest request, CancellationToken cancellationToken) =>
        groupService.ShareDeckAsync(id, request, cancellationToken);

    /// <summary>Shows a shared deck with its accepted cards (read-only).</summary>
    /// <response code="404">No such group of the caller, or the deck is not shared there.</response>
    [HttpGet("{id:guid}/decks/{deckId:guid}")]
    [ProducesResponseType<SharedDeckDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SharedDeckDetailsDto> GetDeck(Guid id, Guid deckId, CancellationToken cancellationToken) =>
        sharedDeckService.GetAsync(id, deckId, cancellationToken);

    /// <summary>Ends the sharing of a deck (its owner or the group owner). Copies stay.</summary>
    /// <response code="403">Someone else's deck, and the caller is not the group owner.</response>
    /// <response code="404">No such group of the caller, or the deck is not shared there.</response>
    [HttpDelete("{id:guid}/decks/{deckId:guid}")]
    [ProducesResponseType<GroupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<GroupDto> UnshareDeck(Guid id, Guid deckId, CancellationToken cancellationToken) =>
        groupService.UnshareDeckAsync(id, deckId, cancellationToken);

    /// <summary>Ranks the members by this week's reviews (since Monday, UTC), then by streak.</summary>
    /// <response code="404">No such group of the caller.</response>
    [HttpGet("{id:guid}/leaderboard")]
    [ProducesResponseType<LeaderboardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<LeaderboardDto> Leaderboard(Guid id, CancellationToken cancellationToken) =>
        groupService.GetLeaderboardAsync(id, cancellationToken);
}
