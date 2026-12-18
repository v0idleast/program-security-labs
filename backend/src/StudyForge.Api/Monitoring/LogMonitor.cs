using System.Globalization;
using System.Text.Json;

namespace StudyForge.Api.Monitoring;

/// <summary>Counts events of the last minutes in the log files and compares them with limits.</summary>
/// <remarks>Limits are for a few dozen users. Reads only files, so it also works when the server does not.</remarks>
public static class LogMonitor
{
    /// <summary>Minutes that are looked at.</summary>
    public const int WindowMinutes = 15;

    /// <summary>Refused sign-ins of all accounts together.</summary>
    public const int FailedSignIns = 10;

    /// <summary>Requests of one user or address that were refused or found nothing.</summary>
    public const int RefusedPerSource = 30;

    /// <summary>Requests that ended with a server error.</summary>
    public const int ServerErrors = 3;

    /// <summary>Exports by one user.</summary>
    public const int ExportsPerUser = 20;

    /// <summary>Finds what is above its limit.</summary>
    /// <param name="lines">Log lines; unreadable ones are skipped but counted.</param>
    /// <param name="now">Present moment (UTC).</param>
    public static IReadOnlyList<Alert> Check(IEnumerable<string> lines, DateTimeOffset now)
    {
        int failed = 0, errors = 0, reuse = 0, backupFailures = 0, unreadable = 0;
        var refused = new Dictionary<string, int>();
        var exports = new Dictionary<string, int>();
        foreach (var line in lines)
        {
            try
            {
                using var document = JsonDocument.Parse(line);
                var entry = document.RootElement;
                var time = entry.GetProperty("time").GetDateTimeOffset();
                if (time < now.AddMinutes(-WindowMinutes) || time > now.AddMinutes(1))
                {
                    continue;
                }

                var source = Text(entry, "userId") ?? Text(entry, "ip") ?? "-";
                switch (Text(entry, "event"))
                {
                    case "auth.unknown_email":
                    case "audit" when Text(entry, "action") == "SignIn" && Text(entry, "outcome") == "Denied":
                        failed++;
                        break;
                    case "auth.token_reuse":
                        reuse++;
                        break;
                    case "backup.failed":
                        backupFailures++;
                        break;
                    case "http.request":
                        var status = entry.GetProperty("status").GetInt32();
                        errors += status >= 500 ? 1 : 0;
                        if (status is 401 or 403 or 404 or 429)
                        {
                            refused[source] = refused.GetValueOrDefault(source) + 1;
                        }
                        else if (status == 200 && Text(entry, "path")!.EndsWith("/export", StringComparison.Ordinal))
                        {
                            exports[source] = exports.GetValueOrDefault(source) + 1;
                        }

                        break;
                    default:
                        break;
                }
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
            {
                unreadable++;
            }
        }

        var alerts = new List<Alert>();
        Add(failed >= FailedSignIns, "sign-in", $"{failed} refused sign-ins (limit {FailedSignIns})");
        Add(reuse > 0, "token-reuse", $"{reuse} copied refresh tokens were used");
        Add(errors >= ServerErrors, "server-errors", $"{errors} requests ended with an error of the server (limit {ServerErrors})");
        Add(backupFailures > 0, "backup", $"{backupFailures} backups failed");
        Add(unreadable > 0, "log", $"{unreadable} unreadable lines in the log");
        foreach (var (source, count) in refused.Where(r => r.Value >= RefusedPerSource))
        {
            Add(true, "refused", $"{count} refused or unsuccessful requests from {source} (limit {RefusedPerSource})");
        }

        foreach (var (source, count) in exports.Where(e => e.Value >= ExportsPerUser))
        {
            Add(true, "export", $"{count} exports by {source} (limit {ExportsPerUser})");
        }

        return alerts;

        void Add(bool isAlert, string name, string text)
        {
            if (isAlert)
            {
                alerts.Add(new Alert(name, string.Create(CultureInfo.InvariantCulture, $"{text}")));
            }
        }
    }

    private static string? Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
