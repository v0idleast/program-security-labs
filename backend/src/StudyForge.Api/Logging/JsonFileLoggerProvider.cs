using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.Options;
using StudyForge.Api.Auth;

namespace StudyForge.Api.Logging;

/// <summary>
/// Writes the log as one JSON object per line into a file per day, with time in UTC, level, component, event and – during a request – request id,
/// user id and address. Line breaks inside values are escaped, so nobody can forge a line by typing one.
/// </summary>
public sealed class JsonFileLoggerProvider : ILoggerProvider
{
    private const string Extension = ".jsonl";
    private const string Prefix = "studyforge-";

    private static readonly JsonWriterOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly IHttpContextAccessor _http;
    private readonly FileLogOptions _options;
    private readonly string? _folder;
    private readonly Lock _lock = new();
    private FileStream? _file;
    private string _day = string.Empty;

    /// <summary>Creates the folder; with an empty folder in the settings nothing is written.</summary>
    public JsonFileLoggerProvider(IOptions<FileLogOptions> options, IHttpContextAccessor http, IHostEnvironment environment)
    {
        _options = options.Value;
        _http = http;
        _folder = FolderOf(_options, environment);
        if (_folder is not null)
        {
            Directory.CreateDirectory(_folder);
        }
    }

    /// <summary>Absolute path of the folder, or <c>null</c> when files are switched off.</summary>
    public static string? FolderOf(FileLogOptions options, IHostEnvironment environment) =>
        string.IsNullOrWhiteSpace(options.Folder) ? null : Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Folder));

    /// <summary>Log files of a folder, oldest first.</summary>
    public static IEnumerable<string> FilesIn(string folder) =>
        Directory.Exists(folder) ? Directory.EnumerateFiles(folder, Prefix + "*" + Extension).Order(StringComparer.Ordinal) : [];

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName) => new JsonLogger(this, categoryName);

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock)
        {
            _file?.Dispose();
            _file = null;
        }
    }

    private void Write(string category, LogLevel level, EventId id, string message, IEnumerable<KeyValuePair<string, object?>>? fields, Exception? exception)
    {
        if (_folder is null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        using var line = new MemoryStream();
        using (var json = new Utf8JsonWriter(line, Compact))
        {
            json.WriteStartObject();
            json.WriteString("time", now.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
            json.WriteString("level", level.ToString());
            json.WriteString("component", category[(category.LastIndexOf('.') + 1)..]);
            json.WriteString("event", id.Name ?? "message");
            json.WriteString("message", LogRedactor.Clean(message));
            if (_http.HttpContext is { } context)
            {
                json.WriteString("requestId", RequestLog.IdOf(context));
                json.WriteString("ip", context.Connection.RemoteIpAddress?.ToString());
                if (context.User.FindFirst(StudyForgeClaims.UserId)?.Value is { } userId)
                {
                    json.WriteString("userId", userId);
                }
            }

            foreach (var (name, value) in fields ?? [])
            {
                if (name != "{OriginalFormat}")
                {
                    WriteField(json, char.ToLowerInvariant(name[0]) + name[1..], value);
                }
            }

            if (exception is not null)
            {
                json.WriteString("exception", LogRedactor.Clean(exception.ToString()));
            }

            json.WriteEndObject();
        }

        line.WriteByte((byte)'\n');
        lock (_lock)
        {
            var file = FileFor(now);
            file.Write(line.GetBuffer(), 0, (int)line.Length);
            file.Flush();
        }
    }

    private static void WriteField(Utf8JsonWriter json, string name, object? value)
    {
        switch (value)
        {
            case null:
                break;
            case var _ when LogRedactor.IsSecretName(name):
                json.WriteString(name, LogRedactor.Removed);
                break;
            case int or long:
                json.WriteNumber(name, Convert.ToInt64(value, CultureInfo.InvariantCulture));
                break;
            default:
                json.WriteString(name, LogRedactor.Clean(Convert.ToString(value, CultureInfo.InvariantCulture)!));
                break;
        }
    }

    private FileStream FileFor(DateTime now)
    {
        var day = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        if (_file is not null && day == _day && _file.Length < _options.MaxFileMegabytes * 1024L * 1024)
        {
            return _file;
        }

        _file?.Dispose();
        if (day != _day)
        {
            DeleteOld(now);
        }

        _day = day;
        var number = 1;
        string path;
        do
        {
            path = Path.Combine(_folder!, $"{Prefix}{day}-{number++:D3}{Extension}");
        }
        while (File.Exists(path) && new FileInfo(path).Length >= _options.MaxFileMegabytes * 1024L * 1024);

        return _file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
    }

    private void DeleteOld(DateTime now)
    {
        var oldest = $"{Prefix}{now.AddDays(-_options.RetentionDays).ToString("yyyyMMdd", CultureInfo.InvariantCulture)}";
        foreach (var file in FilesIn(_folder!).Where(f => string.CompareOrdinal(Path.GetFileName(f), oldest) < 0).ToList())
        {
            File.Delete(file);
        }
    }

    private sealed class JsonLogger(JsonFileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            provider.Write(category, logLevel, eventId, formatter(state, exception), state as IEnumerable<KeyValuePair<string, object?>>, exception);
    }
}
