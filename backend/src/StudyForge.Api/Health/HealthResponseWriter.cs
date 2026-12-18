using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace StudyForge.Api.Health;

/// <summary>Writes the <c>/api/health</c> report as compact JSON for the frontend and monitoring.</summary>
public static class HealthResponseWriter
{
    private static readonly string Version =
        typeof(HealthResponseWriter).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0] ?? "unknown";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        var body = new HealthResponse(
            Status: report.Status.ToString(),
            Version: Version,
            Checks: report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString()));

        context.Response.ContentType = "application/json";
        return context.Response.WriteAsJsonAsync(body, JsonOptions);
    }
}
