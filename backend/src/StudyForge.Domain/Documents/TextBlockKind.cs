namespace StudyForge.Domain.Documents;

/// <summary>Role of a <see cref="TextBlock"/> in the document structure.</summary>
public enum TextBlockKind
{
    /// <summary>A heading that starts a section.</summary>
    Heading,

    /// <summary>Body text.</summary>
    Paragraph,
}
