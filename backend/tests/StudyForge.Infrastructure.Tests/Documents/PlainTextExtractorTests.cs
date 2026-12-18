using System.Text;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;
using StudyForge.Infrastructure.Documents;

namespace StudyForge.Infrastructure.Tests.Documents;

public sealed class PlainTextExtractorTests
{
    private readonly PlainTextExtractor _extractor = new();

    [Fact]
    public async Task Windows1251Sample_IsDecodedAndStructured()
    {
        await using var file = Samples.Open("infosec-uk-cp1251.txt");

        var result = await _extractor.ExtractAsync(file, default);

        result.Blocks.Where(b => b.Kind == TextBlockKind.Heading).Select(b => b.Text).Should().Equal(
            "ІНФОРМАЦІЙНА БЕЗПЕКА", "Основні властивості інформації", "Загрози та засоби захисту");
        result.Blocks.Should().Contain(b => b.Text.StartsWith("Конфіденційність означає", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EnglishSample_FindsNumberedHeadings()
    {
        await using var file = Samples.Open("algorithms-en.txt");

        var result = await _extractor.ExtractAsync(file, default);

        result.Blocks.Where(b => b.Kind == TextBlockKind.Heading).Select(b => (b.Text, b.Level)).Should().Equal(
            ("Sorting Algorithms", 1), ("1. Comparison sorts", 1), ("1.1 Merge sort", 2), ("1.2 Quicksort", 2), ("2. Non-comparison sorts", 1));
    }

    [Fact]
    public async Task Utf8Text_WithMarkdownHeadings()
    {
        var bytes = Encoding.UTF8.GetBytes("# Мітоз\n\nПоділ клітини.");

        var result = await _extractor.ExtractAsync(new MemoryStream(bytes), default);

        result.Blocks.Should().Equal(TextBlock.Heading("Мітоз", 1), TextBlock.Paragraph("Поділ клітини."));
    }

    [Fact]
    public async Task BinaryData_FailsWithAReadableMessage()
    {
        var act = () => _extractor.ExtractAsync(new MemoryStream(Samples.Bytes("invalid/random-bytes.txt")), default);

        (await act.Should().ThrowAsync<DocumentExtractionException>()).Which.Message.Should().StartWith("The file does not contain readable text");
    }
}
