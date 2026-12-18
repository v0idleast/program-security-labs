using System.Diagnostics;

namespace StudyForge.Api.Logging;

/// <summary>
/// One line per request with its result, and the header <c>X-Request-Id</c>, by which a report of a user can be found in the log. Only the path is
/// written: no query, no body, no headers.
/// </summary>
public sealed class RequestLog(RequestDelegate next, ILogger<RequestLog> logger)
{
    /// <summary>Response header with the request id.</summary>
    public const string Header = "X-Request-Id";

    private static readonly EventId Finished = new(1001, "http.request");

    /// <summary>Id of a request; the same as in the <c>traceId</c> of error answers.</summary>
    public static string IdOf(HttpContext context) => Activity.Current?.TraceId.ToHexString() ?? context.TraceIdentifier;

    /// <summary>Handles a request.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();
        var id = IdOf(context);
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[Header] = id; // this late, because the exception handler clears the headers set before
            return Task.CompletedTask;
        });
        try
        {
            await next(context);
        }
        finally
        {
            var status = context.Response.StatusCode;
            logger.Log(
                LevelOf(context, status),
                Finished,
                "{Method} {Path} {Status} {DurationMs} ms",
                context.Request.Method,
                context.Request.Path.Value,
                status,
                (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    private static LogLevel LevelOf(HttpContext context, int status) => status switch
    {
        >= 500 => LogLevel.Error,
        401 or 403 or 429 => LogLevel.Warning,
        _ => context.Request.Path.StartsWithSegments("/api/health") ? LogLevel.Debug : LogLevel.Information,
    };
}
