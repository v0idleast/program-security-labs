using System.Net;
using System.Text.Json;
using StudyForge.Application.Generation;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Generation;
using StudyForge.Infrastructure.Generation;

namespace StudyForge.Infrastructure.Tests.Generation;

/// <summary>The optional Claude adapter against a stubbed network: no key, no cost.</summary>
public sealed class ClaudeCardGeneratorTests
{
    private const string FakeKey = "not-a-real-key";

    private static readonly CardGenerationRequest Request =
        new(new Passage([new PassageSection(Guid.NewGuid(), null, "Osmosis is the diffusion of water.")]), [CardKind.Basic], 3, UseAi: true);

    private static ClaudeCardGenerator Generator(StubHandler handler, bool enabled = true, string? key = FakeKey)
    {
        var settings = new AiSettings { Provider = AiProvider.Claude, Claude = { Enabled = enabled } };
        return new ClaudeCardGenerator(new ClaudeModelCatalog(settings, key), settings, key, handler);
    }

    private static HttpResponseMessage Message(string text, string stop) => StubHandler.Json(JsonSerializer.Serialize(new
    {
        id = "msg_1",
        type = "message",
        role = "assistant",
        model = "claude-opus-5-5",
        content = stop == "refusal" ? [] : new object[] { new { type = "text", text } },
        stop_reason = stop,
        usage = new { input_tokens = 120, output_tokens = 30 },
    }));

    [Theory]
    [InlineData(false, FakeKey, ClaudeModelCatalog.NotEnabledMessage)] // a key alone never activates the paid provider
    [InlineData(true, null, ClaudeModelCatalog.NoKeyMessage)]
    [InlineData(true, " ", ClaudeModelCatalog.NoKeyMessage)]
    [InlineData(false, null, ClaudeModelCatalog.NotEnabledMessage)]
    public async Task WithoutTheSwitchAndAKey_NothingIsSent(bool enabled, string? key, string reason)
    {
        var handler = new StubHandler((_, _) => throw new InvalidOperationException("must not be called"));

        var error = (await Generator(handler, enabled, key).Invoking(g => g.GenerateAsync(Request, default)).Should().ThrowAsync<CardGenerationException>()).Which;

        error.Failure.Should().Be(GenerationFailure.Disabled);
        error.Message.Should().Be(reason);
        handler.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task AnEnabledProvider_SendsAStructuredRequest_AndReadsTheAnswer()
    {
        var handler = new StubHandler((_, _) => Message("""{"cards":[{"question":"What is osmosis?","answer":"Diffusion of water","explanation":""}]}""", "end_turn"));

        var result = await Generator(handler).GenerateAsync(Request, default);

        result.Should().BeEquivalentTo(new { Provider = GenerationProvider.Claude, Model = "claude-opus-5-5", InputTokens = 120, OutputTokens = 30 });
        result.Cards.Should().ContainSingle();
        var json = JsonDocument.Parse(handler.Calls.Single().Body).RootElement;
        json.GetProperty("model").GetString().Should().Be("claude-opus-5-5");
        json.GetProperty("output_config").GetProperty("format").GetProperty("type").GetString().Should().Be("json_schema");
        json.GetProperty("output_config").GetProperty("format").GetRawText().Should().NotContainAny("minItems", "maxItems", "minimum", "maximum");
    }

    [Fact]
    public async Task ARefusal_IsNotReadAsContent_AndNotRepeated()
    {
        var handler = new StubHandler((_, _) => Message("", "refusal"));
        (await Generator(handler).Invoking(g => g.GenerateAsync(Request, default)).Should().ThrowAsync<CardGenerationException>()).Which.Failure.Should().Be(GenerationFailure.Refused);
        handler.Calls.Should().ContainSingle();
    }

    [Fact]
    public async Task AnApiError_IsReportedWithoutTheKey()
    {
        var handler = new StubHandler((_, _) => StubHandler.Json("""{"type":"error","error":{"type":"authentication_error","message":"invalid x-api-key"}}""", HttpStatusCode.Unauthorized));
        var error = (await Generator(handler).Invoking(g => g.GenerateAsync(Request, default)).Should().ThrowAsync<CardGenerationException>()).Which;
        error.Failure.Should().Be(GenerationFailure.Unavailable);
        error.Message.Should().Be(ClaudeCardGenerator.ErrorMessage);
        error.ToString().Should().NotContain(FakeKey);
    }
}
