using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Api.ErrorHandling;

/// <summary>
/// The single place where exceptions become HTTP responses. Every error leaves the API as an
/// RFC 7807 <see cref="ProblemDetails"/> document; unexpected errors never leak internals.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            RequestValidationException e => new ValidationProblemDetails(e.Errors.ToDictionary())
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
            },
            DomainValidationException e => new ValidationProblemDetails(new Dictionary<string, string[]> { [e.Field] = [e.Message] })
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
            },
            AuthenticationFailedException e => Problem(StatusCodes.Status401Unauthorized, "Authentication failed", e.Message),
            AccessDeniedException e => Problem(StatusCodes.Status403Forbidden, "Access denied", e.Message),
            DomainConflictException e => Problem(StatusCodes.Status409Conflict, "Conflict", e.Message),
            ConflictException e => Problem(StatusCodes.Status409Conflict, "Conflict", e.Message),
            EntityNotFoundException e => Problem(StatusCodes.Status404NotFound, "Resource not found", e.Message),
            InvalidStateTransitionException e => Problem(StatusCodes.Status409Conflict, "Invalid state transition", e.Message),
            DomainException e => Problem(StatusCodes.Status400BadRequest, "Domain rule violated", e.Message),
            // Kestrel limits hit outside the upload action's own guard (e.g. a huge JSON body).
            BadHttpRequestException e => Problem(e.StatusCode, e.StatusCode == StatusCodes.Status413PayloadTooLarge ? "Payload too large" : "Bad request", null),
            _ => Problem(StatusCodes.Status500InternalServerError, "An unexpected error occurred", null),
        };

        if (problem.Status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem,
        });
    }

    private static ProblemDetails Problem(int status, string title, string? detail) =>
        new() { Status = status, Title = title, Detail = detail };
}
