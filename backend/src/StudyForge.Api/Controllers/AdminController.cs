using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyForge.Api.Auth;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Admin;
using StudyForge.Application.Auditing;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Users;

namespace StudyForge.Api.Controllers;

/// <summary>Administration: accounts, AI limits and status, usage and audit log. Administrators only.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = UserRoles.Admin, Policy = AuthenticationSetup.SecondFactorPolicy)]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class AdminController(AdminService adminService, AuditTrail auditTrail) : ControllerBase
{
    /// <summary>Lists accounts, with search and filters.</summary>
    [HttpGet("users")]
    [ProducesResponseType<PagedResult<AdminUserDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<AdminUserDto>> Users([FromQuery] UserQuery query, CancellationToken cancellationToken) =>
        adminService.ListUsersAsync(query, cancellationToken);

    /// <summary>Returns one account.</summary>
    [HttpGet("users/{id:guid}")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AdminUserDto> GetUser(Guid id, CancellationToken cancellationToken) => adminService.GetUserAsync(id, cancellationToken);

    /// <summary>Blocks an account: ends its sessions at once, cancels its card generation and hides the decks it shares. Not possible for the caller's own account (409).</summary>
    [HttpPost("users/{id:guid}/block")]
    [AuditRefused(AuditAction.BlockUser)]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AdminUserDto> Block(Guid id, CancellationToken cancellationToken) => adminService.BlockAsync(id, cancellationToken);

    /// <summary>Unblocks an account.</summary>
    [HttpPost("users/{id:guid}/unblock")]
    [AuditRefused(AuditAction.UnblockUser)]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AdminUserDto> Unblock(Guid id, CancellationToken cancellationToken) => adminService.UnblockAsync(id, cancellationToken);

    /// <summary>Removes the second factor of somebody who lost the phone and the recovery codes, and ends their sessions. Not possible for the caller's own account (409).</summary>
    [HttpPost("users/{id:guid}/two-factor/reset")]
    [AuditRefused(AuditAction.ResetTwoFactor)]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AdminUserDto> ResetTwoFactor(Guid id, CancellationToken cancellationToken) => adminService.ResetTwoFactorAsync(id, cancellationToken);

    /// <summary>Sets the daily AI limit of an account; <c>null</c> returns it to the default.</summary>
    [HttpPut("users/{id:guid}/quota")]
    [AuditRefused(AuditAction.ChangeAiLimit)]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AdminUserDto> SetQuota(Guid id, SetAiQuotaRequest request, CancellationToken cancellationToken) =>
        adminService.SetAiQuotaAsync(id, request, cancellationToken);

    /// <summary>Reports how much was generated in the last days, and the size of the system.</summary>
    [HttpGet("usage")]
    [ProducesResponseType<UsageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<UsageDto> Usage([FromQuery] UsageQuery query, CancellationToken cancellationToken) =>
        adminService.GetUsageAsync(query.Days, cancellationToken);

    /// <summary>Reports whether the AI provider works, its models and limits.</summary>
    [HttpGet("ai")]
    [ProducesResponseType<AdminAiDto>(StatusCodes.Status200OK)]
    public Task<AdminAiDto> Ai(CancellationToken cancellationToken) => adminService.GetAiAsync(cancellationToken);

    /// <summary>Searches the audit log, newest first.</summary>
    [HttpGet("audit")]
    [ProducesResponseType<PagedResult<AuditEntryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<AuditEntryDto>> Audit([FromQuery] AuditQuery query, CancellationToken cancellationToken) =>
        auditTrail.SearchAsync(query, cancellationToken);
}
