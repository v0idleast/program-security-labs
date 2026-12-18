using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;

namespace StudyForge.Infrastructure.Documents;

/// <summary>
/// Reads PDF and Word files in a process of its own (<see cref="DocumentReaderProcess"/>). Uploaded files are untrusted and the libraries
/// that read them can be driven into a stack overflow, endless work or gigabytes of memory by a small prepared file. None of that can be
/// caught or interrupted inside the server; a process can simply be ended.
/// </summary>
/// <remarks>The process gets the file on standard input, a memory limit, and none of the server's environment (which may hold keys).</remarks>
public sealed class IsolatedTextExtractor(DocumentFileType fileType, DocumentSettings settings, ILogger<IsolatedTextExtractor> logger) : ITextExtractor
{
    /// <summary>Shown when the reading process crashed or used too much memory.</summary>
    public const string TooComplexMessage = "The document is damaged or too complex to be read.";

    /// <summary>Memory for .NET objects in the process. The largest allowed documents need about a third of it.</summary>
    private const long MaxHeapBytes = 1536L * 1024 * 1024;

    /// <summary>Longest accepted answer; about five times the longest text that is allowed.</summary>
    private const int MaxAnswerBytes = 64 * 1024 * 1024;

    private static readonly string Application = Path.Combine(AppContext.BaseDirectory, "StudyForge.Api.dll");

    private static readonly string[] PassedOn = ["PATH", "HOME", "TMPDIR", "TEMP", "TMP", "SystemRoot", "DOTNET_ROOT"];

    /// <inheritdoc/>
    public DocumentFileType FileType => fileType;

    /// <inheritdoc/>
    public async Task<ExtractedText> ExtractAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        using var process = Process.Start(StartInfo()) ?? throw new InvalidOperationException("The document reader could not be started.");
        try
        {
            // Read while writing: a process that fills its output would otherwise wait for ever. Crash reports can be long and are dropped.
            var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null, cancellationToken);
            var answer = ReadLimitedAsync(process.StandardOutput.BaseStream, cancellationToken);
            await SendAsync(content, process, cancellationToken);
            var bytes = await answer;
            if (bytes is not null)
            {
                await errors;
                await process.WaitForExitAsync(cancellationToken);
            }

            if (bytes is null || process.ExitCode != 0)
            {
                logger.LogWarning("The document reader failed ({Reason})", bytes is null ? "too much text" : $"exit code {process.ExitCode}");
                throw new DocumentExtractionException(TooComplexMessage);
            }

            var result = JsonSerializer.Deserialize<DocumentReaderProcess.Answer>(bytes)!;
            return result.Blocks is { } blocks ? new ExtractedText(blocks, result.PageCount) : throw new DocumentExtractionException(result.Error ?? TooComplexMessage);
        }
        finally
        {
            End(process);
        }
    }

    private static async Task SendAsync(Stream content, Process process, CancellationToken cancellationToken)
    {
        try
        {
            await content.CopyToAsync(process.StandardInput.BaseStream, cancellationToken);
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // It ended before it had read everything; the exit code tells.
        }
    }

    /// <summary>The whole answer, or <c>null</c> when it is longer than any allowed document.</summary>
    private static async Task<byte[]?> ReadLimitedAsync(Stream output, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await output.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxAnswerBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static void End(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception)
        {
            // It has just ended by itself.
        }
    }

    private ProcessStartInfo StartInfo()
    {
        var start = new ProcessStartInfo(DotnetHost())
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(Application);
        foreach (var argument in DocumentReaderProcess.ArgumentsFor(fileType, settings))
        {
            start.ArgumentList.Add(argument);
        }

        var allowed = PassedOn.Select(name => (name, value: Environment.GetEnvironmentVariable(name))).Where(v => v.value is not null).ToList();
        start.Environment.Clear();
        allowed.ForEach(v => start.Environment[v.name] = v.value);
        start.Environment["DOTNET_GCHeapHardLimit"] = $"0x{MaxHeapBytes:x}";
        start.Environment["DOTNET_gcServer"] = "0";
        start.Environment["DOTNET_gcConcurrent"] = "0";
        start.Environment["DOTNET_TieredPGO"] = "0"; // starts faster
        return start;
    }

    /// <summary>The <c>dotnet</c> program this application runs on (<c>…/shared/Microsoft.NETCore.App/10.0.0/</c> lies three levels below it).</summary>
    private static string DotnetHost()
    {
        var name = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        var host = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", name));
        return File.Exists(host) ? host : name;
    }
}
