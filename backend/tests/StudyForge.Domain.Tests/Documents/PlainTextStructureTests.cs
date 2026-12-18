using StudyForge.Domain.Documents;

namespace StudyForge.Domain.Tests.Documents;

public sealed class PlainTextStructureTests
{
    [Fact]
    public void SplitsParagraphsAtBlankLines_AndKeepsLineBreaksInside()
    {
        var blocks = PlainTextStructure.Parse("First line\nstill first.\r\n\r\n  \nSecond paragraph.");

        blocks.Should().Equal(TextBlock.Paragraph("First line\nstill first."), TextBlock.Paragraph("Second paragraph."));
    }

    [Fact]
    public void RecognisesMarkdownHeadings_WithLevels()
    {
        var blocks = PlainTextStructure.Parse("# Biology\n\n## Cells ##\nCells are small.\n\n### Деталі\nТекст.");

        blocks.Should().Equal(
            TextBlock.Heading("Biology", 1),
            TextBlock.Heading("Cells", 2),
            TextBlock.Paragraph("Cells are small."),
            TextBlock.Heading("Деталі", 3),
            TextBlock.Paragraph("Текст."));
    }

    [Fact]
    public void RecognisesUnderlinedHeadings() =>
        PlainTextStructure.Parse("Genetics\n========\nGenes carry traits.\n\nAlleles\n-------\nVariants of a gene.")
            .Should().Equal(
                TextBlock.Heading("Genetics", 1),
                TextBlock.Paragraph("Genes carry traits."),
                TextBlock.Heading("Alleles", 2),
                TextBlock.Paragraph("Variants of a gene."));

    [Theory]
    [InlineData("Photosynthesis", 1)]
    [InlineData("ВСТУП", 1)]
    [InlineData("Тема 3 Клітинна мембрана", 1)]
    [InlineData("2.1 Light reactions", 2)]
    [InlineData("1. Introduction", 1)]
    [InlineData("3.2.1 Calvin cycle", 3)]
    public void AShortStandAloneLine_FollowedByText_IsAHeading(string line, int level) =>
        PlainTextStructure.Parse($"{line}\n\nBody text follows here.")[0].Should().Be(TextBlock.Heading(line, level));

    [Theory]
    [InlineData("This line ends with a full stop.")]
    [InlineData("Is this a question?")]
    [InlineData("for example lower case start")]
    [InlineData("- a bullet item")]
    [InlineData("2.1 lower case after number")]
    [InlineData("A very long line that has far too many words in it to be any kind of heading at all")]
    public void OtherStandAloneLines_StayParagraphs(string line) =>
        PlainTextStructure.Parse($"{line}\n\nBody text follows here.")[0].Kind.Should().Be(TextBlockKind.Paragraph);

    [Fact]
    public void TheLastLine_IsNeverAnImplicitHeading() =>
        PlainTextStructure.Parse("Body text.\n\nThe End").Should().Equal(TextBlock.Paragraph("Body text."), TextBlock.Paragraph("The End"));

    [Fact]
    public void EmptyText_GivesNoBlocks() => PlainTextStructure.Parse(" \n\n \t").Should().BeEmpty();
}
