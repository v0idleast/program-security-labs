using System.Globalization;
using System.Text.Json;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;

namespace StudyForge.Infrastructure.Documents;

/// <summary>
/// The other end of <see cref="IsolatedTextExtractor"/>: the application started a second time with <see cref="Argument"/> reads one
/// document from standard input, writes its text as JSON to standard output and ends. It opens no database, port or configuration.
/// </summary>
public static class DocumentReaderProcess
{
    /// <summary>First command-line argument that turns the program into a document reader.</summary>
    public const string Argument = "--read-document";

    private const int StackBytes = 2 * 1024 * 1024;

    /// <summary>Whether the program was started as a document reader.</summary>
    public static bool IsRequested(string[] args) => args is [Argument, _, _, _];

    internal static string[] ArgumentsFor(DocumentFileType format, DocumentSettings settings) =>
    [
        Argument,
        format.ToString(),
        settings.MaxPdfPages.ToString(CultureInfo.InvariantCulture),
        settings.ProcessingTimeoutSeconds.ToString(CultureInfo.InvariantCulture),
    ];

    /// <summary>Reads the document. The exit code is 0 also for a document that cannot be read; the reason is in the answer.</summary>
    public static async Task<int> RunAsync(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var settings = new DocumentSettings { MaxPdfPages = int.Parse(args[2], CultureInfo.InvariantCulture) };
        ITextExtractor extractor = Enum.Parse<DocumentFileType>(args[1]) switch
        {
            DocumentFileType.Pdf => new PdfTextExtractor(settings),
            DocumentFileType.Docx => new DocxTextExtractor(),
            var other => throw new NotSupportedException($"{other} is not read in a process of its own."),
        };

        // Normally the server ends this process when the time is up; this is for the case that the server itself is gone.
        using var watchdog = new Timer(
            _ => Environment.Exit(1), null, TimeSpan.FromSeconds(int.Parse(args[3], CultureInfo.InvariantCulture) + 10), Timeout.InfiniteTimeSpan);

        using var content = new MemoryStream();
        await Console.OpenStandardInput().CopyToAsync(content);
        content.Position = 0;
        Answer answer;
        try
        {
            var text = await OnOwnStackAsync(() => extractor.ExtractAsync(content, CancellationToken.None));
            answer = new Answer(text.Blocks, text.PageCount, null);
        }
        catch (DocumentExtractionException e)
        {
            answer = new Answer(null, null, e.Message);
        }

        await using var output = Console.OpenStandardOutput();
        await JsonSerializer.SerializeAsync(output, answer);
        return 0;
    }

    /// <summary>
    /// Runs the library with a stack of fixed size. The default differs between operating systems, and with it how deep a document may be
    /// nested; real documents need a small part of this.
    /// </summary>
    private static Task<T> OnOwnStackAsync<T>(Func<Task<T>> read)
    {
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        new Thread(
            () =>
            {
                try
                {
                    result.SetResult(read().GetAwaiter().GetResult());
                }
                catch (Exception e)
                {
                    result.SetException(e);
                }
            },
            StackBytes).Start();
        return result.Task;
    }

    /// <param name="Blocks">Extracted text, or <c>null</c>.</param>
    /// <param name="PageCount">Number of pages, if the format has pages.</param>
    /// <param name="Error">Message for the student when the document cannot be read.</param>
    internal sealed record Answer(IReadOnlyList<TextBlock>? Blocks, int? PageCount, string? Error);
}
