using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using StudyForge.Application.Generation;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Generation;
using StudyForge.Infrastructure.Generation;

namespace StudyForge.Infrastructure.Tests.Generation;

/// <summary>The Ollama adapter against a stubbed network; no test talks to a real model.</summary>
public sealed class OllamaCardGeneratorTests
{
    private const string Tags = """{"models":[{"name":"qwen3:8b"},{"name":"qwen3:4b"},{"name":"other:1b"},{"name":"big:cloud"},{"name":"alias:1","remote_model":"big","remote_host":"https://ollama.com"}]}""";
    private const string Cards = """{"cards":[{"question":"What is osmosis?","answer":"Diffusion of water","explanation":""}]}""";

    private static readonly CardGenerationRequest Request =
        new(new Passage([new PassageSection(Guid.NewGuid(), null, "Osmosis is the diffusion of water.")]), [CardKind.Basic], 3, UseAi: true, "qwen3:8b", Seed: 42);

    private static AiSettings Settings(params string[] models) => new()
    {
        Ollama = { Models = [.. models.Select(m => new OllamaModelSettings { Name = m })], RequestTimeoutSeconds = 1 },
    };

    private static OllamaCardGenerator Generator(StubHandler handler, AiSettings? settings = null)
    {
        settings ??= Settings("qwen3:8b", "qwen3:4b");
        return new OllamaCardGenerator(new OllamaClient(settings, handler), settings, NullLogger<OllamaCardGenerator>.Instance);
    }

    private static HttpResponseMessage Chat(string content, string done = "stop", int input = 200, int output = 50) =>
        StubHandler.Json(JsonSerializer.Serialize(new { message = new { role = "assistant", content }, done_reason = done, prompt_eval_count = input, eval_count = output }));

    private static StubHandler Server(Func<string, HttpResponseMessage> chat, string loaded = """{"models":[]}""") => new((path, body) => path switch
    {
        "/api/tags" => StubHandler.Json(Tags),
        "/api/ps" => StubHandler.Json(loaded),
        "/api/generate" => StubHandler.Json("{}"),
        _ => chat(body),
    });

    private static async Task<CardGenerationException> FailureOf(OllamaCardGenerator generator, CardGenerationRequest? request = null) =>
        (await generator.Invoking(g => g.GenerateAsync(request ?? Request, default)).Should().ThrowAsync<CardGenerationException>()).Which;

    [Fact]
    public async Task ARequest_IsLocalStructuredAndWithoutThinking()
    {
        var handler = Server(_ => Chat(Cards));

        var result = await Generator(handler).GenerateAsync(Request, default);

        result.Should().BeEquivalentTo(new { Provider = GenerationProvider.Ollama, Model = "qwen3:8b", InputTokens = 200, OutputTokens = 50 });
        result.Cards.Should().ContainSingle();
        var (_, body, request) = handler.Calls.Single(c => c.Path == "/api/chat");
        request.RequestUri!.IsLoopback.Should().BeTrue();
        var json = JsonDocument.Parse(body).RootElement;
        json.GetProperty("model").GetString().Should().Be("qwen3:8b");
        json.GetProperty("think").GetBoolean().Should().BeFalse();
        json.GetProperty("stream").GetBoolean().Should().BeFalse();
        json.GetProperty("truncate").GetBoolean().Should().BeFalse();
        json.GetProperty("format").GetProperty("properties").GetProperty("cards").GetProperty("maxItems").GetInt32().Should().Be(3);
        json.GetProperty("options").GetProperty("num_ctx").GetInt32().Should().Be(8192);
        json.GetProperty("options").GetProperty("num_predict").GetInt32().Should().Be(2048);
        json.GetProperty("options").GetProperty("seed").GetInt32().Should().Be(42);
        handler.Calls.Should().NotContain(c => c.Path.Contains("pull"));
    }

    [Fact]
    public async Task TheOtherApprovedModel_IsUnloadedFirst_ButForeignModelsAreLeftAlone()
    {
        var handler = Server(_ => Chat(Cards), """{"models":[{"name":"qwen3:4b"},{"name":"qwen3:8b"},{"name":"other:1b"}]}""");

        await Generator(handler).GenerateAsync(Request, default);

        var unload = handler.Calls.Should().ContainSingle(c => c.Path == "/api/generate").Subject;
        JsonDocument.Parse(unload.Body).RootElement.GetProperty("model").GetString().Should().Be("qwen3:4b");
        JsonDocument.Parse(unload.Body).RootElement.GetProperty("keep_alive").GetInt32().Should().Be(0);
        handler.Calls.FindIndex(c => c.Path == "/api/generate").Should().BeLessThan(handler.Calls.FindIndex(c => c.Path == "/api/chat"));
    }

    [Theory]
    [InlineData("qwen3:14b")] // approved but not installed
    [InlineData("other:1b")] // installed but not approved
    [InlineData("alias:1")] // a local name for a cloud model
    public async Task AModelThatIsNotApprovedAndInstalledLocally_IsNeverUsed(string model)
    {
        var handler = Server(_ => Chat(Cards));

        var error = await FailureOf(Generator(handler, Settings("qwen3:8b", "qwen3:14b", "alias:1")), Request with { Model = model });

        error.Failure.Should().Be(GenerationFailure.ModelMissing);
        error.Message.Should().Contain(model);
        handler.Calls.Should().NotContain(c => c.Path == "/api/chat");
    }

    [Fact]
    public async Task OllamaNotRunning_IsReported()
    {
        var error = await FailureOf(Generator(new StubHandler((_, _, _) => throw new HttpRequestException("refused"))));
        error.Failure.Should().Be(GenerationFailure.Unavailable);
        error.Message.Should().Be(OllamaClient.NotRunningMessage);
        error.AffectsWholeJob.Should().BeTrue();
    }

    [Fact]
    public async Task AnInternalError_IsReportedWithoutDetails()
    {
        var error = await FailureOf(Generator(Server(_ => StubHandler.Json("""{"error":"llama runner crashed at /secret/path"}""", HttpStatusCode.InternalServerError))));
        error.Failure.Should().Be(GenerationFailure.Unavailable);
        error.Message.Should().Be(OllamaClient.ErrorMessage);
    }

    [Fact]
    public async Task AModelRemovedInTheMeantime_IsReported() =>
        (await FailureOf(Generator(Server(_ => StubHandler.Json("""{"error":"model not found"}""", HttpStatusCode.NotFound))))).Failure.Should().Be(GenerationFailure.ModelMissing);

    [Fact]
    public async Task SlowAnswers_TimeOut_AfterOneRetry()
    {
        var chats = 0;
        var handler = new StubHandler(async (request, _, token) =>
        {
            if (request.RequestUri!.AbsolutePath != "/api/chat")
            {
                return StubHandler.Json(Tags);
            }

            chats++;
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("not reached");
        });

        var error = await FailureOf(Generator(handler));

        error.Failure.Should().Be(GenerationFailure.Timeout);
        chats.Should().Be(2);
    }

    [Fact]
    public async Task Cancelling_StopsTheRequestAtOnce_AndIsNotATimeout()
    {
        using var cancel = new CancellationTokenSource();
        var handler = new StubHandler(async (request, _, token) =>
        {
            if (request.RequestUri!.AbsolutePath != "/api/chat")
            {
                return StubHandler.Json(Tags);
            }

            await cancel.CancelAsync();
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("not reached");
        });

        await Generator(handler).Invoking(g => g.GenerateAsync(Request, cancel.Token)).Should().ThrowAsync<OperationCanceledException>();
        handler.Calls.Count(c => c.Path == "/api/chat").Should().Be(1);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("")]
    [InlineData("null")]
    public async Task AMalformedEnvelope_IsAnInvalidResponse(string envelope) =>
        (await FailureOf(Generator(Server(_ => StubHandler.Json(envelope))))).Failure.Should().Be(GenerationFailure.InvalidResponse);

    [Theory]
    [InlineData("I'd rather not.")]
    [InlineData("""{"cards":[]}""")]
    [InlineData("""{"cards":[{"question":"Who won the 1998 World Cup?","answer":"France"}]}""")]
    public async Task UnusableContent_IsTriedTwice_ThenReported(string content)
    {
        var handler = Server(_ => Chat(content));
        (await FailureOf(Generator(handler))).Failure.Should().Be(GenerationFailure.InvalidResponse);
        handler.Calls.Count(c => c.Path == "/api/chat").Should().Be(2);
    }

    [Fact]
    public async Task ACutOffAnswer_IsAskedAgain_ForFewerCards()
    {
        var handler = Server(body => body.Contains("Create exactly 3") ? Chat("{\"cards\":[{", done: "length") : Chat(Cards));
        (await Generator(handler).GenerateAsync(Request, default)).Cards.Should().ContainSingle();
        handler.Calls.Where(c => c.Path == "/api/chat").Last().Body.Should().Contain("Create exactly 1 ");
    }

    [Fact]
    public async Task APromptRefusedAsTooLong_IsReported_NotCut()
    {
        (await FailureOf(Generator(Server(_ => StubHandler.Json("""{"error":"the input length exceeds the context length"}""", HttpStatusCode.BadRequest)))))
            .Failure.Should().Be(GenerationFailure.PromptTooLong);
        (await FailureOf(Generator(Server(_ => Chat(Cards, input: 8192, output: 50))))).Failure.Should().Be(GenerationFailure.PromptTooLong);
    }

    [Fact]
    public async Task RepeatedText_IsAskedWithMoreVariety()
    {
        var handler = Server(_ => Chat(Cards));
        await Generator(handler).GenerateAsync(Request with { Variation = 1 }, default);
        JsonDocument.Parse(handler.Calls.Single(c => c.Path == "/api/chat").Body).RootElement.GetProperty("options").GetProperty("temperature").GetDouble().Should().BeApproximately(0.4, 0.001);
    }

    [Fact]
    public async Task TheCatalog_ListsApprovedModels_AndWhetherTheyAreInstalled()
    {
        var settings = Settings("qwen3:8b", "qwen3:14b");
        var status = await new OllamaModelCatalog(new OllamaClient(settings, Server(_ => Chat(Cards))), settings).CheckAsync(default);

        status.IsAvailable.Should().BeTrue();
        status.Models.Select(m => (m.Name, m.IsInstalled, m.IsDefault)).Should().Equal(("qwen3:8b", true, true), ("qwen3:14b", false, false));
    }

    [Fact]
    public async Task TheCatalog_ExplainsWhyAiIsUnavailable()
    {
        var settings = Settings("qwen3:8b");
        var stopped = await new OllamaModelCatalog(new OllamaClient(settings, new StubHandler((_, _, _) => throw new HttpRequestException())), settings).CheckAsync(default);
        stopped.Should().BeEquivalentTo(new { IsAvailable = false, Reason = OllamaClient.NotRunningMessage });
        var empty = await new OllamaModelCatalog(new OllamaClient(settings, new StubHandler((_, _) => StubHandler.Json("""{"models":[]}"""))), settings).CheckAsync(default);
        empty.Should().BeEquivalentTo(new { IsAvailable = false, Reason = "The AI model qwen3:8b is not installed in Ollama." });
    }
}
