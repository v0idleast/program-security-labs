namespace StudyForge.Domain.Documents;

/// <summary>
/// One structural piece of extracted text: a heading (with its level, 1 = top) or a paragraph.
/// Extractors produce blocks; <see cref="TextNormalizer"/> cleans them and <see cref="TextChunker"/> groups them.
/// </summary>
/// <param name="Kind">Heading or paragraph.</param>
/// <param name="Text">Raw or normalised text; a paragraph may still contain line breaks.</param>
/// <param name="Level">Heading level from 1 (top); 0 for paragraphs.</param>
public sealed record TextBlock(TextBlockKind Kind, string Text, int Level = 0)
{
    /// <summary>Deepest heading level that is kept; deeper headings are treated as this level.</summary>
    public const int MaxHeadingLevel = 6;

    /// <summary>Creates a heading block; the level is clamped to 1…<see cref="MaxHeadingLevel"/>.</summary>
    public static TextBlock Heading(string text, int level = 1) =>
        new(TextBlockKind.Heading, text, Math.Clamp(level, 1, MaxHeadingLevel));

    /// <summary>Creates a paragraph block.</summary>
    public static TextBlock Paragraph(string text) => new(TextBlockKind.Paragraph, text);
}
