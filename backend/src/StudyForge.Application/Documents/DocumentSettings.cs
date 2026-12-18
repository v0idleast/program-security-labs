using StudyForge.Domain.Documents;

namespace StudyForge.Application.Documents;

/// <summary>Limits of the document pipeline; bound from the <c>Documents</c> configuration section.</summary>
public sealed class DocumentSettings
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "Documents";

    /// <summary>Token budget of one chunk.</summary>
    public int MaxChunkTokens { get; set; } = TextChunker.DefaultMaxTokens;

    /// <summary>PDFs with more pages are rejected.</summary>
    public int MaxPdfPages { get; set; } = 300;

    /// <summary>Documents with more characters of extracted text are rejected.</summary>
    public int MaxTextCharacters { get; set; } = 2_000_000;

    /// <summary>Most megabytes of uploaded files one student may keep.</summary>
    public int MaxStorageMbPerStudent { get; set; } = 500;

    /// <summary><see cref="MaxStorageMbPerStudent"/> in bytes.</summary>
    public long MaxStorageBytesPerStudent => MaxStorageMbPerStudent * 1024L * 1024L;

    /// <summary>Time limit for extracting one document.</summary>
    public int ProcessingTimeoutSeconds { get; set; } = 120;

    /// <summary>
    /// How often extraction of one document may be started before an interruption (application
    /// stopped or crashed while processing it) is treated as a failure instead of being retried.
    /// </summary>
    public int MaxProcessingAttempts { get; set; } = 3;

    /// <summary>
    /// After this many seconds without queued work the worker checks the database for documents that are
    /// waiting but not in the queue (for example after a failed attempt) and queues them again.
    /// </summary>
    public int IdleSweepSeconds { get; set; } = 30;

    /// <summary><see cref="ProcessingTimeoutSeconds"/> as a time span.</summary>
    public TimeSpan ProcessingTimeout => TimeSpan.FromSeconds(ProcessingTimeoutSeconds);

    /// <summary>Whether every value is in its allowed range.</summary>
    public bool IsValid() =>
        MaxChunkTokens >= TextChunker.MinMaxTokens && MaxPdfPages > 0 && MaxStorageMbPerStudent > 0 && MaxTextCharacters > 0
        && ProcessingTimeoutSeconds > 0 && MaxProcessingAttempts > 0 && IdleSweepSeconds > 0;
}
