using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using StudyForge.Application.Auditing;
using StudyForge.Domain.Auditing;

namespace StudyForge.Api.Auth;

/// <summary>Notes refused administrative changes of signed-in users in the audit log; otherwise the standard behaviour.</summary>
public sealed class AuditingAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private const string Reason = "Not an administrator.";

    private readonly AuthorizationMiddlewareResultHandler _standard = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden
            && context.GetEndpoint()?.Metadata.GetMetadata<AuditRefusedAttribute>() is { } audited
            && Guid.TryParse(context.User.FindFirst(StudyForgeClaims.UserId)?.Value, out var userId)
            && Guid.TryParse(context.GetRouteValue("id")?.ToString(), out var targetId)
            && targetId != Guid.Empty)
        {
            await context.RequestServices.GetRequiredService<AuditTrail>().RecordDeniedAsync(
                userId, audited.Action, AuditTarget.User, targetId, Reason, context.RequestAborted);
        }

        await _standard.HandleAsync(next, context, policy, authorizeResult);
    }
}
