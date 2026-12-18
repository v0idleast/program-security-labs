using StudyForge.Application.Cards;
using StudyForge.Application.Generation;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Generation;
using StudyForge.Infrastructure.Generation;

namespace StudyForge.Infrastructure.Tests.Generation;

public sealed class RuleBasedCardGeneratorTests
{
    private const string Text = "Osmosis is the diffusion of water. Осмос — це дифузія води. This splitting, called photolysis, releases oxygen. Atoms are the units of matter.";

    private static async Task<IReadOnlyList<CardContent>> Generate(params CardKind[] kinds)
    {
        var passage = new Passage([new PassageSection(Guid.NewGuid(), null, Text)]);
        var result = await new RuleBasedCardGenerator().GenerateAsync(new CardGenerationRequest(passage, kinds, 10, UseAi: false), default);
        result.Provider.Should().Be(GenerationProvider.RuleBased);
        result.Model.Should().BeNull();
        result.Cards.Should().OnlyContain(c => c.ChunkId == passage.Sections[0].ChunkId);
        return [.. result.Cards.Select(c => c.Content)];
    }

    [Fact]
    public async Task QuestionsFollowTheLanguageAndNumberOfTheTerm() => (await Generate(CardKind.Basic)).Should().Equal(
        new BasicCardContent("What is Osmosis?", "The diffusion of water."),
        new BasicCardContent("Що таке Осмос?", "Дифузія води."),
        new BasicCardContent("What are Atoms?", "The units of matter."));

    [Fact]
    public async Task Gaps_HideTheTerm() => (await Generate(CardKind.Cloze)).Should().Contain(new ClozeCardContent("This splitting, called {{c1::photolysis}}, releases oxygen."))
        .And.Contain(new ClozeCardContent("{{c1::Осмос}} — це дифузія води."));

    [Fact]
    public async Task BothKinds_Alternate() => (await Generate(CardKind.Basic, CardKind.Cloze)).Select(c => c is BasicCardContent).Should().Contain(true).And.Contain(false);

    [Fact]
    public async Task MultipleChoice_BecomesGaps_AndResultsAreDeterministic()
    {
        var first = await Generate(CardKind.MultipleChoice);
        first.Should().HaveCount(4).And.AllBeOfType<ClozeCardContent>();
        (await Generate(CardKind.MultipleChoice)).Should().Equal(first);
    }
}
