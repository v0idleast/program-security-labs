using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;
using StudyForge.Infrastructure.Documents;

namespace StudyForge.Infrastructure.Tests.Documents;

public sealed class PdfTextExtractorTests
{
    private static async Task<ExtractedText> ExtractAsync(string sample, DocumentSettings? settings = null, CancellationToken token = default)
    {
        await using var file = Samples.Open(sample);
        return await new PdfTextExtractor(settings ?? new DocumentSettings()).ExtractAsync(file, token);
    }

    private static string AllText(ExtractedText result) =>
        TextNormalizer.NormalizeParagraph(string.Join('\n', result.Blocks.Select(b => b.Text)));

    [Fact]
    public async Task UkrainianPdf_KeepsCyrillicText_AndFindsHeadingsBySize()
    {
        var result = await ExtractAsync("cell-membrane-uk.pdf");

        result.PageCount.Should().Be(2);
        // The bold font of this file maps Cyrillic "к" to Latin "\u0138"; normalisation repairs it.
        result.Blocks.Where(b => b.Kind == TextBlockKind.Heading).Select(TextNormalizer.Normalize).Select(b => (b.Text, b.Level)).Should().Equal(
            ("Тема 3. Клітинна мембрана", 1),
            ("3.1 Будова мембрани", 2),
            ("3.2 Функції мембрани", 2),
            ("3.3 Транспорт речовин", 2),
            ("3.4 Мембранний потенціал", 2),
            ("3.5 Міжклітинні контакти", 2),
            ("3.6 Підсумки", 2),
            ("Контрольні запитання", 1));
        var text = AllText(result);
        text.Should().Contain("Клітинна мембрана (плазмалема) — це тонка еластична оболонка");
        text.Should().Contain("рідинно-мозаїчною").And.Contain("Бар'єрна функція").And.Contain("ендоцитозу");
    }

    [Fact]
    public async Task PageNumbers_AreDropped()
    {
        var result = await ExtractAsync("cell-membrane-uk.pdf");

        result.Blocks.Should().NotContain(b => b.Text.Trim() == "1" || b.Text.Trim() == "2");
    }

    [Fact]
    public async Task EnglishPdf_IsReadInOrder()
    {
        var result = await ExtractAsync("photosynthesis-en.pdf");

        result.Blocks[0].Should().Be(TextBlock.Heading("Lecture 5. Photosynthesis", 1));
        var text = AllText(result);
        text.IndexOf("Light-dependent reactions", StringComparison.Ordinal).Should().BeLessThan(text.IndexOf("The Calvin cycle", StringComparison.Ordinal));
        text.Should().Contain("glyceraldehyde-3-phosphate");
    }

    [Fact]
    public async Task ScannedPdf_IsReportedAsHavingNoTextLayer()
    {
        var act = () => ExtractAsync("scanned-page.pdf");

        (await act.Should().ThrowAsync<DocumentExtractionException>()).Which.Message.Should().Be(PdfTextExtractor.ScannedMessage);
    }

    [Theory]
    [InlineData("invalid/truncated.pdf")]
    [InlineData("invalid/renamed-text.pdf")]
    [InlineData("invalid/broken.docx")]
    public async Task DamagedPdf_FailsWithAReadableMessage(string sample)
    {
        var act = () => ExtractAsync(sample);

        (await act.Should().ThrowAsync<DocumentExtractionException>()).Which.Message.Should().Be("The PDF file is damaged or cannot be read.");
    }

    [Fact]
    public async Task TooManyPages_IsRejected()
    {
        var act = () => ExtractAsync("cell-membrane-uk.pdf", new DocumentSettings { MaxPdfPages = 1 });

        (await act.Should().ThrowAsync<DocumentExtractionException>()).Which.Message.Should().StartWith("The PDF has 2 pages; at most 1 pages are supported.");
    }

    [Fact]
    public async Task Cancellation_IsNotReportedAsADamagedFile()
    {
        var act = () => ExtractAsync("cell-membrane-uk.pdf", token: new CancellationToken(canceled: true));

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
