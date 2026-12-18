using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using StudyForge.Application.Generation;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Infrastructure.Generation;

/// <summary>
/// Optional generator using the paid Anthropic API. Used only with <c>Ai:Provider = Claude</c>, <c>Ai:Claude:Enabled = true</c>
/// and a key; otherwise it refuses before creating a client. Never used as a fallback for another provider.
/// </summary>
public sealed class ClaudeCardGenerator(ClaudeModelCatalog catalog, AiSettings settings, string? apiKey, HttpMessageHandler? handler = null)
    : LlmCardGenerator, IDisposable
{
    public const string ErrorMessage = "The Claude service could not be reached.";
    public const string RefusedMessage = "Claude declined to make cards from part of the text.";

    private HttpClient? _http;
    private AnthropicClient? _client;

    protected override GenerationProvider Provider => GenerationProvider.Claude;

    protected override TokenBudget Budget => new(200_000, settings.Claude.MaxOutputTokens);

    public void Dispose()
    {
        _client?.Dispose();
        _http?.Dispose();
    }

    protected override Task<string> PrepareAsync(CardGenerationRequest request, CancellationToken cancellationToken) =>
        catalog.UnavailableReason is { } reason
            ? throw new CardGenerationException(GenerationFailure.Disabled, reason)
            : Task.FromResult(settings.Claude.Model);

    protected override async Task<LlmReply> SendAsync(CardPrompt prompt, string model, CardGenerationRequest request, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(settings.Claude.RequestTimeoutSeconds));
        try
        {
            var message = await Client().Messages.Create(
                new MessageCreateParams
                {
                    Model = model,
                    MaxTokens = settings.Claude.MaxOutputTokens,
                    System = prompt.System,
                    Messages = [new UserMessageParam { Content = prompt.User }],
                    OutputConfig = new OutputConfig { Effort = Effort.Low, Format = new JsonOutputFormat { Schema = ToSchema(prompt.Schema) } },
                },
                timeout.Token);
            return Read(message);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CardGenerationException(GenerationFailure.Timeout, OllamaClient.TimeoutMessage);
        }
        catch (Exception e) when (e is AnthropicException or HttpRequestException)
        {
            throw new CardGenerationException(GenerationFailure.Unavailable, ErrorMessage, e);
        }
    }

    private static LlmReply Read(Message message)
    {
        // The stop reason decides whether the content may be read at all.
        if (message.StopReason is { } reason && reason == StopReason.Refusal)
        {
            throw new CardGenerationException(GenerationFailure.Refused, RefusedMessage);
        }

        var text = string.Concat(message.Content.Select(b => b.Value).OfType<Anthropic.Models.Messages.TextBlock>().Select(b => b.Text));
        return new LlmReply(text, message.StopReason is { } stop && stop == StopReason.MaxTokens, (int)message.Usage.InputTokens, (int)message.Usage.OutputTokens);
    }

    /// <summary>The API does not accept size and range limits in a schema; the parser checks them anyway.</summary>
    private static Dictionary<string, JsonElement> ToSchema(JsonObject schema)
    {
        var copy = schema.DeepClone();
        RemoveLimits(copy);
        return copy.Deserialize<Dictionary<string, JsonElement>>()!;
    }

    private static void RemoveLimits(JsonNode? node)
    {
        if (node is not JsonObject obj)
        {
            return;
        }

        foreach (var name in (string[])["minItems", "maxItems", "minimum", "maximum"])
        {
            obj.Remove(name);
        }

        foreach (var (_, child) in obj)
        {
            RemoveLimits(child);
        }
    }

    private AnthropicClient Client()
    {
        _http ??= handler is null ? new HttpClient() : new HttpClient(handler);
        return _client ??= new AnthropicClient { ApiKey = apiKey, HttpClient = _http, MaxRetries = 1 };
    }
}
