using StudyForge.Domain.Generation;

namespace StudyForge.Domain.Tests.Generation;

public sealed class DefinitionFinderTests
{
    [Theory]
    [InlineData("Photosynthesis is the process by which plants make glucose.", "Photosynthesis", "the process by which plants make glucose.")]
    [InlineData("A binary tree is a tree whose nodes have at most two children.", "binary tree", "a tree whose nodes have at most two children.")]
    [InlineData("Osmosis refers to the diffusion of water.", "Osmosis", "the diffusion of water.")]
    [InlineData("Осмос — це дифузія води через напівпроникну мембрану.", "Осмос", "дифузія води через напівпроникну мембрану.")]
    [InlineData("Ген — ділянка молекули ДНК, що визначає ознаку.", "Ген", "ділянка молекули ДНК, що визначає ознаку.")]
    [InlineData("Клітинна мембрана (плазмалема) — це тонка оболонка клітини.", "Клітинна мембрана", "тонка оболонка клітини.")]
    [InlineData("Latency: the delay before a transfer begins.", "Latency", "the delay before a transfer begins.")]
    public void Definitions_AreFound(string text, string term, string body)
    {
        var found = DefinitionFinder.Find(text).Should().ContainSingle().Subject;
        found.Term.Should().Be(term);
        found.Body.Should().Be(body);
        found.Sentence.Should().Be(text);
    }

    [Theory]
    [InlineData("This splitting, called photolysis, releases oxygen.", "photolysis")]
    [InlineData("Зворотний процес називають екзоцитозом.", "екзоцитозом")]
    public void SentencesThatNameATerm_AreFound(string text, string term)
    {
        var found = DefinitionFinder.Find(text).Should().ContainSingle().Subject;
        found.Term.Should().Be(term);
        found.Body.Should().BeNull();
    }

    [Theory]
    [InlineData("It is the best known example of a cell.")]
    [InlineData("This is a very long introduction to the topic.")]
    [InlineData("Efficient sorting is important because many algorithms need it.")]
    [InlineData("Example: take any two numbers and add them.")]
    [InlineData("Наприклад — це не визначення, а лише приклад тексту.")]
    [InlineData("Plants grow quickly in spring and slowly in winter.")]
    [InlineData("A cell is a cell that contains other parts.")] // the term occurs twice, so a gap would give it away
    [InlineData("{{c1::X}} is the thing that breaks cloze markup.")]
    [InlineData("")]
    public void OtherSentences_AreLeftAlone(string text) => DefinitionFinder.Find(text).Should().BeEmpty();

    [Fact]
    public void TheSameTextGivesTheSameResult_WithoutRepeatedTerms()
    {
        const string Text = "Osmosis is the diffusion of water. Atoms are the units of matter.\n\nOsmosis is a kind of transport.";

        var first = DefinitionFinder.Find(Text);

        first.Select(d => d.Term).Should().Equal("Osmosis", "Atoms");
        first[1].IsPlural.Should().BeTrue();
        DefinitionFinder.Find(Text).Should().Equal(first);
    }
}
