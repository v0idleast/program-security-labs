using StudyForge.Application.Generation;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Tests.Generation;

public sealed class LlmCardGeneratorTests
{
    private const string Good = """{"cards":[{"question":"What is osmosis?","answer":"Diffusion of water","explanation":""},{"bad":true}]}""";

    private static readonly CardGenerationRequest Request = new(Passages.Of("Osmosis is the diffusion of water."), [CardKind.Basic], 4, UseAi: true, "m");

    private static LlmReply Reply(string text, bool truncated = false) => new(text, truncated, 100, 10);

    [Fact]
    public async Task AGoodAnswer_IsReturnedWithCounts()
    {
        var result = await new FakeLlm(_ => Reply(Good)).GenerateAsync(Request, default);

        result.Should().BeEquivalentTo(new { Provider = GenerationProvider.Ollama, Model = "m", Discarded = 1, InputTokens = 100, OutputTokens = 10 });
        result.Cards.Should().ContainSingle();
    }

    [Fact]
    public async Task AnUnusableAnswer_IsTriedOnceMore_WithAnotherSeed()
    {
        var llm = new FakeLlm(n => Reply(n == 0 ? "nonsense" : Good));

        var result = await llm.GenerateAsync(Request, default);

        result.InputTokens.Should().Be(200);
        llm.Seeds.Should().Equal(0, 1);
    }

    [Fact]
    public async Task TwoUnusableAnswers_Fail_AffectingOnlyThisPassage()
    {
        var llm = new FakeLlm(_ => Reply("nonsense"));

        var error = (await llm.Invoking(l => l.GenerateAsync(Request, default)).Should().ThrowAsync<CardGenerationException>()).Which;

        error.Failure.Should().Be(GenerationFailure.InvalidResponse);
        error.AffectsWholeJob.Should().BeFalse();
        error.Tokens.Should().Be((200, 20));
        llm.Counts.Should().HaveCount(2);
    }

    [Fact]
    public async Task ACutOffAnswer_IsRetriedWithFewerCards()
    {
        var llm = new FakeLlm(n => n == 0 ? Reply("{\"cards\":[{", truncated: true) : Reply(Good));
        await llm.GenerateAsync(Request, default);
        llm.Counts.Should().Equal(4, 2);
    }

    [Theory]
    [InlineData(GenerationFailure.Timeout, 2, true)]
    [InlineData(GenerationFailure.Unavailable, 1, true)]
    [InlineData(GenerationFailure.ModelMissing, 1, true)]
    [InlineData(GenerationFailure.Refused, 1, false)]
    public async Task Failures_AreRetriedOnlyWhenItCanHelp(GenerationFailure failure, int calls, bool wholeJob)
    {
        var llm = new FakeLlm(_ => throw new CardGenerationException(failure, "x"));

        var error = (await llm.Invoking(l => l.GenerateAsync(Request, default)).Should().ThrowAsync<CardGenerationException>()).Which;

        llm.Counts.Should().HaveCount(calls);
        error.AffectsWholeJob.Should().Be(wholeJob);
    }

    [Fact]
    public async Task APromptThatDoesNotFit_IsNeverSent()
    {
        var llm = new FakeLlm(_ => Reply(Good)) { Limit = new TokenBudget(2000, 1000) };
        var request = Request with { Passage = Passages.Of(string.Join(' ', Enumerable.Repeat("осмос", 2000))) };

        (await llm.Invoking(l => l.GenerateAsync(request, default)).Should().ThrowAsync<CardGenerationException>())
            .Which.Failure.Should().Be(GenerationFailure.PromptTooLong);
        llm.Counts.Should().BeEmpty();
    }

    [Theory]
    [InlineData("a")]
    [InlineData("я")]
    public void TheLargestPassage_FitsTheDefaultContext(string letter)
    {
        var budget = new OllamaSettings().Budget;
        var tokensPerLetter = letter == "a" ? 4 : 2.5;
        var text = string.Concat(Enumerable.Repeat(letter, (int)(budget.MaxPassageTokens * tokensPerLetter)));
        foreach (var kind in Enum.GetValues<CardKind>())
        {
            budget.Fits(CardPromptBuilder.Build(Request with { Passage = Passages.Of(text), Kinds = [kind] }, 10).FullText).Should().BeTrue();
        }
    }

    [Fact]
    public async Task Fallback_UsesRules_AndReportsWhy()
    {
        var ai = new FakeGenerator { Behaviour = (_, _) => throw new CardGenerationException(GenerationFailure.Unavailable, "Not running.") { Tokens = (7, 3) } };
        var rules = new FakeGenerator { Behaviour = (r, _) => Task.FromResult(new CardGenerationResult([], GenerationProvider.RuleBased)) };

        var result = await new FallbackCardGenerator(ai, rules).GenerateAsync(Request, default);

        result.Provider.Should().Be(GenerationProvider.RuleBased);
        result.Failure!.Message.Should().Be("Not running.");
        (result.InputTokens, result.OutputTokens).Should().Be((7, 3));
    }

    [Fact]
    public async Task Fallback_NeverCallsTheAi_WhenRulesWereAskedFor_AndPassesCancellationOn()
    {
        var ai = new FakeGenerator();
        await new FallbackCardGenerator(ai, new FakeGenerator()).GenerateAsync(Request with { UseAi = false }, default);
        ai.Requests.Should().BeEmpty();

        ai.Behaviour = (_, _) => throw new OperationCanceledException();
        var rules = new FakeGenerator();
        await new FallbackCardGenerator(ai, rules).Invoking(g => g.GenerateAsync(Request, default)).Should().ThrowAsync<OperationCanceledException>();
        rules.Requests.Should().BeEmpty();
    }

    private sealed class FakeLlm(Func<int, LlmReply> reply) : LlmCardGenerator
    {
        public List<int> Counts { get; } = [];

        public List<int> Seeds { get; } = [];

        public TokenBudget Limit { get; init; } = new(8192, 2048);

        protected override GenerationProvider Provider => GenerationProvider.Ollama;

        protected override TokenBudget Budget => Limit;

        protected override Task<string> PrepareAsync(CardGenerationRequest request, CancellationToken cancellationToken) => Task.FromResult(request.Model!);

        protected override Task<LlmReply> SendAsync(CardPrompt prompt, string model, CardGenerationRequest request, CancellationToken cancellationToken)
        {
            Counts.Add(prompt.Count);
            Seeds.Add(request.Seed);
            return Task.FromResult(reply(Counts.Count - 1));
        }
    }
}
