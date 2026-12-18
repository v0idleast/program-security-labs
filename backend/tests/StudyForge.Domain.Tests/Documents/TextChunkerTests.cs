using StudyForge.Domain.Documents;

namespace StudyForge.Domain.Tests.Documents;

public sealed class TextChunkerTests
{
    private static string Words(int count, string word = "word") => string.Join(' ', Enumerable.Repeat(word, count));

    [Fact]
    public void TextWithoutHeadings_IsGroupedIntoOneChunkWithoutHeading()
    {
        var chunks = TextChunker.Split([TextBlock.Paragraph("First paragraph."), TextBlock.Paragraph("Second paragraph.")]);

        chunks.Should().ContainSingle().Which.Should().Be(new ChunkText(null, "First paragraph.\n\nSecond paragraph.", TokenEstimator.Estimate("First paragraph.\n\nSecond paragraph.")));
    }

    [Fact]
    public void EveryHeading_StartsANewChunk_WithItsPath()
    {
        var chunks = TextChunker.Split(
        [
            TextBlock.Paragraph("Intro text."),
            TextBlock.Heading("Cells", 1),
            TextBlock.Paragraph("Cells are units of life."),
            TextBlock.Heading("Membrane", 2),
            TextBlock.Paragraph("The membrane controls transport."),
            TextBlock.Heading("Nucleus", 2),
            TextBlock.Paragraph("The nucleus stores DNA."),
            TextBlock.Heading("Tissues", 1),
            TextBlock.Paragraph("Tissues are groups of cells."),
        ]);

        chunks.Select(c => c.Heading).Should().Equal(null, "Cells", "Cells › Membrane", "Cells › Nucleus", "Tissues");
        chunks.Select(c => c.Text).Should().Equal(
            "Intro text.", "Cells are units of life.", "The membrane controls transport.", "The nucleus stores DNA.", "Tissues are groups of cells.");
    }

    [Fact]
    public void HeadingsWithoutBody_OnlyExtendThePath()
    {
        var chunks = TextChunker.Split(
        [
            TextBlock.Heading("Part I", 1),
            TextBlock.Heading("Chapter 1", 2),
            TextBlock.Heading("Section 1.1", 3),
            TextBlock.Paragraph("Body."),
            TextBlock.Heading("Section 1.2", 3),
        ]);

        chunks.Should().ContainSingle().Which.Heading.Should().Be("Part I › Chapter 1 › Section 1.1");
    }

    [Fact]
    public void ParagraphsOfALongSection_AreSplitAtParagraphBoundaries()
    {
        var paragraph = Words(150); // 150 × 5 chars ≈ 188 tokens
        var blocks = new List<TextBlock> { TextBlock.Heading("Long", 1) };
        blocks.AddRange(Enumerable.Repeat(TextBlock.Paragraph(paragraph), 5));

        var chunks = TextChunker.Split(blocks, maxTokens: 400);

        chunks.Should().HaveCount(3);
        chunks.Should().OnlyContain(c => c.Heading == "Long" && c.TokenEstimate <= 400);
        chunks.SelectMany(c => c.Text.Split("\n\n")).Should().HaveCount(5).And.OnlyContain(p => p == paragraph);
    }

    [Fact]
    public void AParagraphOverTheBudget_IsCutAtSentenceEnds()
    {
        var sentences = Enumerable.Range(1, 12).Select(i => $"Sentence number {i} explains one more idea about photosynthesis in plants.").ToList();

        var chunks = TextChunker.Split([TextBlock.Paragraph(string.Join(' ', sentences))], maxTokens: 100);

        chunks.Should().HaveCountGreaterThan(1).And.OnlyContain(c => c.TokenEstimate <= 100);
        chunks.Should().OnlyContain(c => c.Text.EndsWith('.'));
        string.Join(' ', chunks.Select(c => c.Text)).Should().Be(string.Join(' ', sentences));
    }

    [Fact]
    public void AGiantSentence_IsCutBetweenWords()
    {
        var sentence = Words(1000, "photosynthesis");

        var chunks = TextChunker.Split([TextBlock.Paragraph(sentence)], maxTokens: 200);

        chunks.Should().OnlyContain(c => c.TokenEstimate <= 200 && !c.Text.StartsWith(' ') && c.Text.Split(' ').All(w => w == "photosynthesis"));
        chunks.Sum(c => c.Text.Split(' ').Length).Should().Be(1000);
    }

    [Fact]
    public void UkrainianText_KeepsItsStructure_AndStaysWithinTheBudget()
    {
        var paragraph = "Фотосинтез — це процес, під час якого рослини перетворюють енергію світла на хімічну енергію. ";
        var chunks = TextChunker.Split(
        [
            TextBlock.Heading("Розділ 1. Фотосинтез", 1),
            TextBlock.Paragraph(string.Concat(Enumerable.Repeat(paragraph, 30)).Trim()),
        ], maxTokens: 300);

        chunks.Should().HaveCountGreaterThan(1).And.OnlyContain(c => c.Heading == "Розділ 1. Фотосинтез" && c.TokenEstimate <= 300);
        chunks[0].Text.Should().StartWith("Фотосинтез — це процес");
    }

    [Fact]
    public void EmptyBlocks_AreIgnored() =>
        TextChunker.Split([TextBlock.Paragraph(" "), TextBlock.Heading("", 1), TextBlock.Paragraph("")]).Should().BeEmpty();

    [Fact]
    public void VeryLongHeadingPaths_KeepTheirEnd()
    {
        var chunks = TextChunker.Split([TextBlock.Heading(new string('A', 200), 1), TextBlock.Heading(new string('B', 200), 2), TextBlock.Paragraph("x")]);

        chunks[0].Heading.Should().HaveLength(TextChunker.HeadingMaxLength).And.StartWith("…").And.EndWith("BBB");
    }

    [Fact]
    public void RejectsATooSmallBudget() =>
        FluentActions.Invoking(() => TextChunker.Split([], maxTokens: 10)).Should().Throw<ArgumentOutOfRangeException>();
}
