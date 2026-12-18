using StudyForge.Application.Abstractions;
using StudyForge.Application.Exceptions;

namespace StudyForge.Api.Auth;

/// <summary><see cref="ICurrentUser"/> read from the validated access token of the current HTTP request.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public bool IsAuthenticated => httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public Guid UserId =>
        IsAuthenticated && Guid.TryParse(httpContextAccessor.HttpContext!.User.FindFirst(StudyForgeClaims.UserId)?.Value, out var id)
            ? id
            : throw new AuthenticationFailedException("Authentication is required.");
}
