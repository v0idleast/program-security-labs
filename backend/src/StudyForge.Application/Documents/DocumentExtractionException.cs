namespace StudyForge.Application.Documents;

/// <summary>
/// The text of a document cannot be extracted (damaged file, password protection, scanned pages,
/// no text, too long). The message is shown to the student on the failed document.
/// </summary>
public sealed class DocumentExtractionException : Exception
{
    /// <summary>Creates the exception with a message that is safe to show to the user.</summary>
    public DocumentExtractionException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
