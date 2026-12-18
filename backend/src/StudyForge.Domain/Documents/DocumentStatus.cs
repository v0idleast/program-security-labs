namespace StudyForge.Domain.Documents;

/// <summary>Processing state of a <see cref="Document"/>.</summary>
public enum DocumentStatus
{
    /// <summary>Stored and waiting in the processing queue.</summary>
    Uploaded,

    /// <summary>The background worker is extracting and chunking the text.</summary>
    Extracting,

    /// <summary>Text extracted and split into chunks; ready for card generation.</summary>
    Chunked,

    /// <summary>Cards are being generated from the chunks.</summary>
    Generating,

    /// <summary>Card generation finished.</summary>
    Ready,

    /// <summary>Processing failed; <see cref="Document.ErrorMessage"/> says why. Can be retried.</summary>
    Failed,
}
