using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace StudyForge.Infrastructure.Tests.Documents;

/// <summary>Builds small Word documents in memory with real heading styles.</summary>
public sealed class DocxBuilder
{
    private readonly List<OpenXmlElement> _content = [];

    public DocxBuilder Heading(string text, int level) => Add(Paragraph(text, level == 0 ? "Title" : $"Heading{level}"));

    public DocxBuilder Text(string text) => Add(Paragraph(text, null));

    public DocxBuilder ListItem(string text)
    {
        var paragraph = Paragraph(text, null);
        paragraph.ParagraphProperties!.Append(new NumberingProperties(new NumberingLevelReference { Val = 0 }, new NumberingId { Val = 1 }));
        return Add(paragraph);
    }

    public DocxBuilder Table(params string[][] rows) =>
        Add(new Table(rows.Select(r => new TableRow(r.Select(c => new TableCell(Paragraph(c, null)))))));

    public DocxBuilder Raw(OpenXmlElement element) => Add(element);

    public byte[] Build()
    {
        using var buffer = new MemoryStream();
        using (var document = WordprocessingDocument.Create(buffer, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            main.AddNewPart<StyleDefinitionsPart>().Styles = new Styles(
                Style("Normal", "Normal"), Style("Title", "Title"), Style("Heading1", "heading 1"), Style("Heading2", "heading 2"), Style("Heading3", "heading 3"));
            main.Document = new Document(new Body(_content.Select(e => e.CloneNode(true))));
        }

        return buffer.ToArray();
    }

    public static Paragraph Paragraph(string text, string? style)
    {
        var properties = new ParagraphProperties();
        if (style is not null)
        {
            properties.Append(new ParagraphStyleId { Val = style });
        }

        return new Paragraph(properties, new Run(new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
    }

    private static Style Style(string id, string name) => new(new StyleName { Val = name }) { Type = StyleValues.Paragraph, StyleId = id };

    private DocxBuilder Add(OpenXmlElement element)
    {
        _content.Add(element);
        return this;
    }
}
