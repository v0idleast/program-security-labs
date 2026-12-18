using System.IO.Packaging;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;

namespace StudyForge.Infrastructure.Documents;

/// <summary>
/// Reads Word (.docx) documents with the Open XML SDK. Paragraph styles give the structure: built-in
/// "heading 1…9" and "Title" styles (or an outline level) become headings, list paragraphs keep a
/// bullet, each table row becomes one paragraph with its cells separated by <c>|</c>. Deleted revisions, field codes and duplicate fallback
/// content are skipped.
/// </summary>
public sealed partial class DocxTextExtractor : ITextExtractor
{
    /// <summary>Upper bound for the characters of one XML part (protects against XML bombs).</summary>
    private const long MaxCharactersInPart = 50_000_000;

    /// <summary>
    /// Deepest nesting of elements. Real documents stay far below it (a table inside a table adds three levels). The Open XML SDK walks the
    /// tree recursively, so a tiny file with thousands of nested tables would overflow the stack, which ends the whole server.
    /// </summary>
    private const int MaxDepth = 250;

    public DocumentFileType FileType => DocumentFileType.Docx;

    public Task<ExtractedText> ExtractAsync(Stream content, CancellationToken cancellationToken)
    {
        try
        {
            using var word = WordprocessingDocument.Open(content, isEditable: false, new OpenSettings { MaxCharactersInPart = MaxCharactersInPart });
            EnsureNotTooDeep(word.MainDocumentPart, cancellationToken);
            EnsureNotTooDeep(word.MainDocumentPart?.StyleDefinitionsPart, cancellationToken);
            var body = word.MainDocumentPart?.Document?.Body
                ?? throw new DocumentExtractionException("The Word document has no body text.");
            var headingLevels = ReadHeadingStyles(word.MainDocumentPart!.StyleDefinitionsPart?.Styles);

            var blocks = new List<TextBlock>();
            TableRow? currentRow = null;
            var rowCells = new List<string>();

            void FlushRow()
            {
                var cells = rowCells.Where(c => c.Length > 0).ToList();
                if (cells.Count > 0)
                {
                    blocks.Add(TextBlock.Paragraph(string.Join(" | ", cells)));
                }

                rowCells.Clear();
                currentRow = null;
            }

            foreach (var paragraph in body.Descendants<Paragraph>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (paragraph.Ancestors<AlternateContentFallback>().Any())
                {
                    continue;
                }

                var text = TextOf(paragraph);
                var row = paragraph.Ancestors<TableRow>().FirstOrDefault();
                if (row is not null)
                {
                    // A table row becomes one line "cell | cell | cell", so the row stays together.
                    if (row != currentRow)
                    {
                        FlushRow();
                        currentRow = row;
                    }

                    var cell = paragraph.Ancestors<TableCell>().First();
                    var cellIndex = row.Elements<TableCell>().TakeWhile(c => c != cell).Count();
                    while (rowCells.Count <= cellIndex)
                    {
                        rowCells.Add(string.Empty);
                    }

                    rowCells[cellIndex] = string.Join(' ', new[] { rowCells[cellIndex], text.Replace('\n', ' ').Trim() }.Where(t => t.Length > 0));
                    continue;
                }

                FlushRow();
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                var level = HeadingLevel(paragraph, headingLevels);
                if (level > 0)
                {
                    blocks.Add(TextBlock.Heading(text, level));
                }
                else
                {
                    var isListItem = paragraph.ParagraphProperties?.NumberingProperties is not null;
                    blocks.Add(TextBlock.Paragraph(isListItem ? "• " + text.TrimStart() : text));
                }
            }

            FlushRow();
            return Task.FromResult(new ExtractedText(blocks));
        }
        catch (Exception ex) when (ex is OpenXmlPackageException or InvalidDataException or FileFormatException or XmlException or InvalidOperationException)
        {
            throw new DocumentExtractionException("The Word document is damaged or cannot be read.", ex);
        }
    }

    /// <summary>Reads the XML once as a stream, which needs no stack, before the SDK loads it as a tree.</summary>
    private static void EnsureNotTooDeep(OpenXmlPart? part, CancellationToken cancellationToken)
    {
        if (part is null)
        {
            return;
        }

        using var stream = part.GetStream(FileMode.Open, FileAccess.Read);
        using var reader = XmlReader.Create(
            stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = MaxCharactersInPart });
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reader.Depth > MaxDepth)
            {
                throw new DocumentExtractionException("The Word document is nested too deeply to be read (for example tables inside tables).");
            }
        }
    }

    /// <summary>Style id → heading level, for styles named "heading N"/"Title" or with an outline level.</summary>
    private static Dictionary<string, int> ReadHeadingStyles(Styles? styles)
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var style in styles?.Elements<Style>() ?? [])
        {
            var id = style.StyleId?.Value;
            if (id is null || style.Type?.Value != StyleValues.Paragraph)
            {
                continue;
            }

            var name = style.StyleName?.Val?.Value ?? string.Empty;
            var match = HeadingStyleName().Match(name);
            if (match.Success)
            {
                result[id] = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            }
            else if (name.Equals("Title", StringComparison.OrdinalIgnoreCase))
            {
                result[id] = 1;
            }
            else if (style.StyleParagraphProperties?.OutlineLevel?.Val?.Value is int outline and < 9)
            {
                result[id] = outline + 1;
            }
        }

        return result;
    }

    private static int HeadingLevel(Paragraph paragraph, Dictionary<string, int> headingStyles)
    {
        var properties = paragraph.ParagraphProperties;
        if (properties?.OutlineLevel?.Val?.Value is int outline and < 9)
        {
            return outline + 1;
        }

        var styleId = properties?.ParagraphStyleId?.Val?.Value;
        return styleId is not null && headingStyles.TryGetValue(styleId, out var level) ? level : 0;
    }

    private static string TextOf(Paragraph paragraph)
    {
        var text = new StringBuilder();
        // Text boxes nest paragraphs inside a paragraph; those are read as paragraphs of their own.
        foreach (var element in paragraph.Descendants().Where(e => e.Ancestors<Paragraph>().First() == paragraph))
        {
            switch (element)
            {
                case Text t when !t.Ancestors<AlternateContentFallback>().Any():
                    text.Append(t.Text);
                    break;
                case TabChar:
                    text.Append('\t');
                    break;
                case Break or CarriageReturn:
                    text.Append('\n');
                    break;
                case NoBreakHyphen:
                    text.Append('-');
                    break;
            }
        }

        return text.ToString();
    }

    [GeneratedRegex(@"^heading\s+([1-9])$", RegexOptions.IgnoreCase)]
    private static partial Regex HeadingStyleName();
}
