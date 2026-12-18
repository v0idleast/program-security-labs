namespace StudyForge.Domain.Documents;

/// <summary>File format of an uploaded document; chooses the text extractor.</summary>
public enum DocumentFileType
{
    /// <summary>Portable Document Format with a text layer.</summary>
    Pdf,

    /// <summary>Word document (Office Open XML).</summary>
    Docx,

    /// <summary>Plain text (UTF-8, UTF-16 with BOM or Windows-1251), also used for pasted text.</summary>
    PlainText,
}
