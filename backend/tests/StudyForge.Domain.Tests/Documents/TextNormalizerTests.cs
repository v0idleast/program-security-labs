using StudyForge.Domain.Documents;

namespace StudyForge.Domain.Tests.Documents;

public sealed class TextNormalizerTests
{
    [Fact]
    public void ComposesDecomposedUkrainianLetters()
    {
        // "й" and "ї" written as base letter + combining mark (as some PDFs store them).
        var decomposed = "и\u0306ого і\u0308";

        TextNormalizer.NormalizeParagraph(decomposed).Should().Be("його ї");
    }

    [Fact]
    public void ReplacesSpecialSpaces_AndRemovesInvisibleCharacters()
    {
        var text = "Cell\u00A0wall\u2009and\tmem\u00ADbrane\u200B are\u202Fparts\uFEFF.";

        TextNormalizer.NormalizeParagraph(text).Should().Be("Cell wall and membrane are parts.");
    }

    [Fact]
    public void SplitsTypographicLigatures() =>
        TextNormalizer.NormalizeParagraph("\uFB01rst e\uFB00ect \uFB02ow").Should().Be("first effect flow");

    [Fact]
    public void JoinsTheLinesOfAParagraph_AndCollapsesSpaces() =>
        TextNormalizer.NormalizeParagraph("  Mitochondria   produce\r\nenergy\r\n\r\n  for the cell. ").Should().Be("Mitochondria produce energy for the cell.");

    [Theory]
    [InlineData("The exam-\nple shows", "The example shows")]
    [InlineData("конспек-\nтування лекцій", "конспектування лекцій")]
    [InlineData("COVID-\n19 pandemic", "COVID-19 pandemic")]
    [InlineData("Section A -\nnext", "Section A - next")]
    public void HandlesHyphensAtLineEnds(string input, string expected) =>
        TextNormalizer.NormalizeParagraph(input).Should().Be(expected);

    [Fact]
    public void KeepsListItemsOnTheirOwnLines() =>
        TextNormalizer.NormalizeParagraph("Organelles:\n- nucleus\n- ribosome that\nmakes proteins\n2) vacuole\n• plastid")
            .Should().Be("Organelles:\n- nucleus\n- ribosome that makes proteins\n2) vacuole\n• plastid");

    [Fact]
    public void RemovesControlCharacters() =>
        TextNormalizer.NormalizeParagraph("A\u0001B\u0007C\u001AD").Should().Be("ABCD");

    [Fact]
    public void Normalize_PutsHeadingsOnOneLine_AndKeepsKindAndLevel()
    {
        var block = TextNormalizer.Normalize(TextBlock.Heading("Chapter 2:\n Photosynthesis ", 2));

        block.Should().Be(TextBlock.Heading("Chapter 2: Photosynthesis", 2));
    }

    [Fact]
    public void Normalize_OfWhitespaceOnly_GivesEmptyText() =>
        TextNormalizer.Normalize(TextBlock.Paragraph(" \n\u200B\n ")).Text.Should().BeEmpty();

    [Theory]
    [InlineData("Фун\u0138ції мембрани", "Функції мембрани")]
    [InlineData("мeмбрана", "мембрана")]
    [InlineData("Kлітина", "Клітина")]
    [InlineData("ДНK і PHK", "ДНК і PHK")]
    [InlineData("iPhone-у та e-mail", "iPhone-у та e-mail")]
    [InlineData("Cell membrane", "Cell membrane")]
    public void RepairsLatinLookAlikesInsideCyrillicWords(string input, string expected) =>
        TextNormalizer.NormalizeParagraph(input).Should().Be(expected);
}
