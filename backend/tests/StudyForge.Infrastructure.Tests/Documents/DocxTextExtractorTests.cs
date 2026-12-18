using DocumentFormat.OpenXml.Wordprocessing;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;
using StudyForge.Infrastructure.Documents;

namespace StudyForge.Infrastructure.Tests.Documents;

public sealed class DocxTextExtractorTests
{
    private readonly DocxTextExtractor _extractor = new();

    private Task<ExtractedText> ExtractAsync(byte[] bytes) => _extractor.ExtractAsync(new MemoryStream(bytes), default);

    [Fact]
    public async Task HeadingStylesBecomeHeadings_WithLevels()
    {
        var bytes = new DocxBuilder()
            .Heading("Біологія клітини", 0)
            .Heading("Розділ 1", 1)
            .Text("Клітина — одиниця життя.")
            .Heading("1.1 Мембрана", 2)
            .Text("Мембрана регулює обмін речовин.")
            .Build();

        var result = await ExtractAsync(bytes);

        result.Blocks.Should().Equal(
            TextBlock.Heading("Біологія клітини", 1),
            TextBlock.Heading("Розділ 1", 1),
            TextBlock.Paragraph("Клітина — одиниця життя."),
            TextBlock.Heading("1.1 Мембрана", 2),
            TextBlock.Paragraph("Мембрана регулює обмін речовин."));
        result.PageCount.Should().BeNull();
    }

    [Fact]
    public async Task ListItemsGetABullet_TableRowsBecomeOneLine_EmptyParagraphsAreSkipped()
    {
        var bytes = new DocxBuilder()
            .ListItem("Gene")
            .Text("   ")
            .Table(["Term", "Meaning"], ["Allele", "Variant of a gene"])
            .Build();

        var result = await ExtractAsync(bytes);

        result.Blocks.Select(b => b.Text).Should().Equal("• Gene", "Term | Meaning", "Allele | Variant of a gene");
    }

    [Fact]
    public async Task OutlineLevelOnTheParagraph_MakesAHeading()
    {
        var paragraph = DocxBuilder.Paragraph("Custom heading", null);
        paragraph.ParagraphProperties!.Append(new OutlineLevel { Val = 1 });

        var result = await ExtractAsync(new DocxBuilder().Raw(paragraph).Text("Body").Build());

        result.Blocks[0].Should().Be(TextBlock.Heading("Custom heading", 2));
    }

    [Fact]
    public async Task TabsAndLineBreaksInsideAParagraph_AreKept()
    {
        var paragraph = new Paragraph(new Run(new Text("Term"), new TabChar(), new Text("definition"), new Break(), new Text("next line")));

        var result = await ExtractAsync(new DocxBuilder().Raw(paragraph).Build());

        result.Blocks.Should().ContainSingle().Which.Text.Should().Be("Term\tdefinition\nnext line");
    }

    [Fact]
    public async Task SampleUkrainianDocument_IsReadWithStructure()
    {
        await using var file = Samples.Open("genetics-uk.docx");

        var result = await _extractor.ExtractAsync(file, default);

        result.Blocks.Where(b => b.Kind == TextBlockKind.Heading).Select(b => (b.Text, b.Level)).Should().Equal(
            ("Основи генетики", 1), ("Тема 1. Спадковість і мінливість", 1), ("1.1 Основні поняття", 2), ("1.2 Закони Менделя", 2), ("Тема 2. Мінливість", 1));
        result.Blocks.Should().Contain(TextBlock.Paragraph("• Алель — один із варіантів того самого гена."));
        result.Blocks.Should().Contain(TextBlock.Paragraph("Мутаційна | зміна генетичного матеріалу | так"));
    }

    [Theory]
    [InlineData("broken.docx")]
    [InlineData("renamed-text.pdf")]
    public async Task DamagedFiles_FailWithAReadableMessage(string name)
    {
        var act = () => ExtractAsync(Samples.Bytes(Path.Combine("invalid", name)));

        (await act.Should().ThrowAsync<DocumentExtractionException>()).Which.Message.Should().Be("The Word document is damaged or cannot be read.");
    }

    [Fact]
    public async Task APackageWithoutAWordDocument_FailsWithAReadableMessage()
    {
        var act = () => ExtractAsync(new DocxBuilderWithoutBody().Build());

        await act.Should().ThrowAsync<DocumentExtractionException>();
    }

    private sealed class DocxBuilderWithoutBody
    {
        public byte[] Build()
        {
            using var buffer = new MemoryStream();
            using (var zip = new System.IO.Compression.ZipArchive(buffer, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
            {
                using var writer = new StreamWriter(zip.CreateEntry("[Content_Types].xml").Open());
                writer.Write("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>");
            }

            return buffer.ToArray();
        }
    }
}
