using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using StudyForge.Application.Auditing;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Users;

namespace StudyForge.Api.Auth;

/// <summary>Notes refused administrative changes of signed-in users in the audit log; otherwise the standard behaviour.</summary>
public sealed class AuditingAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private const string Reason = "Not an administrator.";
    private const string NoSecondFactor = "No second factor.";

    private readonly AuthorizationMiddlewareResultHandler _standard = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        var lacksSecondFactor = authorizeResult.Forbidden && context.User.IsInRole(UserRoles.Admin);
        if (authorizeResult.Forbidden
            && context.GetEndpoint()?.Metadata.GetMetadata<AuditRefusedAttribute>() is { } audited
            && Guid.TryParse(context.User.FindFirst(StudyForgeClaims.UserId)?.Value, out var userId)
            && Guid.TryParse(context.GetRouteValue("id")?.ToString(), out var targetId)
            && targetId != Guid.Empty)
        {
            await context.RequestServices.GetRequiredService<AuditTrail>().RecordDeniedAsync(
                userId, audited.Action, AuditTarget.User, targetId, lacksSecondFactor ? NoSecondFactor : Reason, context.RequestAborted);
        }

        if (lacksSecondFactor)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = { Status = StatusCodes.Status403Forbidden, Title = "Second factor needed", Detail = "Turn on two-factor sign-in in your account to open the administration." },
            });
            return;
        }

        await _standard.HandleAsync(next, context, policy, authorizeResult);
    }
}
