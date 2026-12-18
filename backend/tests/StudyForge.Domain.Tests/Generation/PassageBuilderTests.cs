using StudyForge.Domain.Cards;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Domain.Tests.Generation;

public sealed class PassageBuilderTests
{
    private static Chunk NewChunk(string text, string? heading = null) =>
        Chunk.Create(Guid.NewGuid(), 0, new ChunkText(heading, text, TokenEstimator.Estimate(text)));

    private static string Words(int tokens) => string.Join(' ', Enumerable.Repeat("abc", tokens));

    [Fact]
    public void SmallNeighbours_AreMerged_WithTheirHeadingsAndIds()
    {
        var chunks = new[] { NewChunk("Cells live.", "Biology › Cells"), NewChunk("Genes mutate.", "Biology › Genes") };

        var passage = PassageBuilder.Build(chunks, 800, 3000).Should().ContainSingle().Subject;

        passage.Text.Should().Be("[Biology › Cells]\nCells live.\n\n[Biology › Genes]\nGenes mutate.");
        passage.Sections.Select(s => s.ChunkId).Should().Equal(chunks.Select(c => c.Id));
    }

    [Fact]
    public void ANewPassageStarts_WhenTheTargetWouldBeExceeded()
    {
        var passages = PassageBuilder.Build([NewChunk(Words(300)), NewChunk(Words(300)), NewChunk(Words(300))], 700, 3000);

        passages.Select(p => p.Sections.Count).Should().Equal(2, 1);
        passages.Should().OnlyContain(p => p.TokenEstimate <= 700);
    }

    [Fact]
    public void AChunkOverTheTarget_StaysWhole_WhenItFitsTheModel() =>
        PassageBuilder.Build([NewChunk(Words(1500))], 800, 3000).Should().ContainSingle();

    [Fact]
    public void AChunkOverTheHardLimit_IsSplit_LosesNothing_AndKeepsItsId()
    {
        var chunk = NewChunk(string.Join(' ', Enumerable.Range(0, 900).Select(i => $"w{i}")), "Long");

        var passages = PassageBuilder.Build([chunk], 800, 300);

        passages.Count.Should().BeGreaterThan(2);
        passages.Should().OnlyContain(p => p.TokenEstimate <= 300);
        passages.SelectMany(p => p.Sections).Should().OnlyContain(s => s.ChunkId == chunk.Id && s.Heading == "Long");
        string.Join(' ', passages.SelectMany(p => p.Sections).Select(s => s.Text)).Split((char[])[' ', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Should().Equal(chunk.Text.Split(' '));
    }

    [Fact]
    public void NoChunks_NoPassages() => PassageBuilder.Build([], 800, 3000).Should().BeEmpty();

    [Fact]
    public void FindSource_PicksTheSectionTheCardIsAbout()
    {
        var chunks = new[] { NewChunk("Осмос — це дифузія води через мембрану."), NewChunk("Мутації бувають генними та хромосомними.") };
        var passage = PassageBuilder.Build(chunks, 800, 3000)[0];

        passage.FindSource("Які бувають мутації? Генні й хромосомні").ChunkId.Should().Be(chunks[1].Id);
        passage.FindSource("Що таке осмос? Дифузія води").ChunkId.Should().Be(chunks[0].Id);
    }

    [Fact]
    public void Budget_LeavesRoomForInstructionsAndAnswer()
    {
        var budget = new TokenBudget(8192, 2048);

        budget.MaxPassageTokens.Should().Be(3040);
        budget.Fits(new string('a', 4 * 3800)).Should().BeTrue();
        budget.Fits(new string('a', 4 * 3900)).Should().BeFalse();
        budget.Fits(new string('я', (int)(2.5 * 3900))).Should().BeFalse();
    }

    [Theory]
    [InlineData(1, 1, 10)]
    [InlineData(1, 3, 20)]
    [InlineData(2, 3, 20)]
    [InlineData(12, 2, 20)]
    [InlineData(40, 3, 30)]
    [InlineData(5, 3, 2)]
    public void Plan_AsksForEveryCard_OfEveryKind_WithinTheLimits(int passageCount, int kindCount, int requested)
    {
        var passages = Enumerable.Range(0, passageCount).Select(i => new Passage([new PassageSection(Guid.NewGuid(), null, Words(400))])).ToList();
        CardKind[] kinds = [.. Enum.GetValues<CardKind>().Take(kindCount)];
        var plan = new GenerationPlan(passages, kinds, requested, 0, 5);

        var steps = new List<GenerationStep>();
        var remaining = requested;
        while (plan.StepAt(steps.Count, remaining) is { } step)
        {
            steps.Add(step);
            remaining -= step.Count;
        }

        remaining.Should().Be(0);
        steps.Should().OnlyContain(s => s.Count >= 1 && s.Count <= 5);
        steps.Select(s => s.Kind).Distinct().Should().HaveCount(Math.Min(kindCount, requested));
        steps.Select(s => s.PassageIndex).Distinct().Count().Should().BeGreaterThanOrEqualTo(Math.Min(passageCount, Math.Min(requested, (requested + 4) / 5)));
    }

    [Fact]
    public void Plan_StartsAtTheGivenPassage_IsRepeatable_AndEnds()
    {
        var passages = Enumerable.Range(0, 4).Select(_ => new Passage([new PassageSection(Guid.NewGuid(), null, Words(400))])).ToList();
        GenerationPlan Make() => new(passages, [CardKind.Basic, CardKind.Cloze], 20, 2, 5);

        Make().StepAt(0, 20)!.PassageIndex.Should().Be(2);
        Make().StepAt(1, 15)!.PassageIndex.Should().Be(3);
        Make().StepAt(2, 10)!.PassageIndex.Should().Be(0);
        Enumerable.Range(0, 10).Select(i => Make().StepAt(i, 20)).Should().Equal(Enumerable.Range(0, 10).Select(i => Make().StepAt(i, 20)));
        Make().StepAt(Make().MaxSteps, 20).Should().BeNull("a job whose cards are all dropped must still end");
        Make().StepAt(0, 0).Should().BeNull();
    }

    [Fact]
    public void Plan_AsksATinyPassageForFewCards()
    {
        var plan = new GenerationPlan([new Passage([new PassageSection(Guid.NewGuid(), null, Words(40))])], [CardKind.Basic], 10, 0, 5);
        plan.StepAt(0, 10)!.Count.Should().Be(2);
    }

    /// <summary>A 158-page book gave 20 cards about its first ten pages before the passages were spread.</summary>
    [Fact]
    public void Plan_OfALongDocument_CoversAllOfIt_AndTheNextJobReadsOtherText()
    {
        var passages = Enumerable.Range(0, 107).Select(_ => new Passage([new PassageSection(Guid.NewGuid(), null, Words(400))])).ToList();
        List<int> PassagesOf(int first)
        {
            var plan = new GenerationPlan(passages, Enum.GetValues<CardKind>(), 20, first, 5);
            return [.. Enumerable.Range(0, plan.MaxSteps).Select(i => plan.StepAt(i, 20)!.PassageIndex)];
        }

        var first = PassagesOf(0);

        first.Should().OnlyHaveUniqueItems("also the extra steps read text of their own");
        first.Should().Contain(p => p < 12).And.Contain(p => p >= 40 && p < 70).And.Contain(p => p >= 90);
        PassagesOf(1).Should().NotIntersectWith(first);
    }
}
