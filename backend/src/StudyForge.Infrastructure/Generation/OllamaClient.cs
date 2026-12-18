using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using StudyForge.Application.Generation;

namespace StudyForge.Infrastructure.Generation;

/// <summary>
/// Minimal client for the local Ollama HTTP API. Every failure becomes a <see cref="CardGenerationException"/> with
/// a message for the student. It never downloads models, and the default handler ignores proxies and redirects so
/// lecture text cannot leave the computer.
/// </summary>
public sealed class OllamaClient : IDisposable
{
    public const string NotRunningMessage = "Ollama is not running, so the AI model cannot be used.";
    public const string TimeoutMessage = "The AI model took too long to answer.";
    public const string ErrorMessage = "Ollama reported an error, so the AI model cannot be used.";

    private static readonly TimeSpan QuickTimeout = TimeSpan.FromSeconds(5);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _http;
    private readonly OllamaSettings _settings;

    public OllamaClient(AiSettings settings, HttpMessageHandler? handler = null)
    {
        _settings = settings.Ollama;
        _http = new HttpClient(handler ?? new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            ConnectTimeout = TimeSpan.FromSeconds(3),
        })
        {
            BaseAddress = new Uri(_settings.BaseUrl.TrimEnd('/') + "/"),
            Timeout = Timeout.InfiniteTimeSpan, // every call sets its own limit
        };
    }

    public void Dispose() => _http.Dispose();

    /// <summary>Names of the installed local models. Models hosted by Ollama's cloud service are left out.</summary>
    public async Task<IReadOnlyCollection<LocalModel>> ListLocalModelsAsync(CancellationToken cancellationToken)
    {
        var tags = await CallAsync<ModelList>(HttpMethod.Get, "api/tags", null, QuickTimeout, cancellationToken);
        return [.. (tags.Models ?? [])
            .Where(m => m.Name is not null && string.IsNullOrEmpty(m.RemoteHost) && string.IsNullOrEmpty(m.RemoteModel) && !OllamaSettings.IsCloudModel(m.Name))
            .Select(m => new LocalModel(m.Name!, m.Size, $"{m.Details?.ParameterSize} {m.Details?.QuantizationLevel}".Trim() is { Length: > 0 } build ? build : null))];
    }

    /// <summary>Unloads the other approved models, so two of them never share the memory. Models StudyForge does not use are left alone.</summary>
    public async Task UnloadOthersAsync(string model, CancellationToken cancellationToken)
    {
        var loaded = await CallAsync<ModelList>(HttpMethod.Get, "api/ps", null, QuickTimeout, cancellationToken);
        var approved = _settings.ApprovedModels.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var other in (loaded.Models ?? []).Select(m => m.Name).Where(n => n is not null && n != model && approved.Contains(n)))
        {
            await CallAsync<JsonObject>(HttpMethod.Post, "api/generate", new { model = other, keep_alive = 0 }, QuickTimeout, cancellationToken);
        }
    }

    /// <summary>Sends one chat request with a JSON schema and waits for the whole answer.</summary>
    public async Task<LlmReply> ChatAsync(string model, CardPrompt prompt, double temperature, int seed, CancellationToken cancellationToken)
    {
        var body = new
        {
            model,
            messages = new[] { new { role = "system", content = prompt.System }, new { role = "user", content = prompt.User } },
            stream = false,
            think = false,
            truncate = false, // answer with an error instead of silently cutting a prompt that is too long
            shift = false,
            format = prompt.Schema,
            keep_alive = _settings.KeepAlive,
            options = new { num_ctx = _settings.ContextTokens, num_predict = _settings.MaxOutputTokens, temperature, seed },
        };
        var reply = await CallAsync<ChatReply>(HttpMethod.Post, "api/chat", body, TimeSpan.FromSeconds(_settings.RequestTimeoutSeconds), cancellationToken);
        if (reply.PromptEvalCount + reply.EvalCount > _settings.ContextTokens)
        {
            throw new CardGenerationException(GenerationFailure.PromptTooLong, LlmCardGenerator.TooLongMessage);
        }

        return new LlmReply(reply.Message?.Content ?? string.Empty, reply.DoneReason == "length", reply.PromptEvalCount, reply.EvalCount);
    }

    private static CardGenerationException ToFailure(HttpStatusCode status, string body, string? model)
    {
        if (status == HttpStatusCode.NotFound && model is not null)
        {
            return ModelMissing(model);
        }

        return status == HttpStatusCode.BadRequest && body.Contains("context", StringComparison.OrdinalIgnoreCase)
            ? new CardGenerationException(GenerationFailure.PromptTooLong, LlmCardGenerator.TooLongMessage)
            : new CardGenerationException(GenerationFailure.Unavailable, ErrorMessage, new HttpRequestException($"Ollama answered {(int)status}: {body}"));
    }

    internal static CardGenerationException ModelMissing(string model) =>
        new(GenerationFailure.ModelMissing, $"The AI model {model} is not installed in Ollama.");

    private async Task<T> CallAsync<T>(HttpMethod method, string path, object? body, TimeSpan limit, CancellationToken cancellationToken)
        where T : class
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(limit);
        try
        {
            using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body, options: Json) };
            using var response = await _http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                var text = await response.Content.ReadAsStringAsync(timeout.Token);
                var model = body?.GetType().GetProperty("model")?.GetValue(body) as string;
                throw ToFailure(response.StatusCode, text.Length > 300 ? text[..300] : text, model);
            }

            return await response.Content.ReadFromJsonAsync<T>(Json, timeout.Token) ?? throw new JsonException("Empty answer.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CardGenerationException(GenerationFailure.Timeout, TimeoutMessage);
        }
        catch (Exception e) when (e is HttpRequestException or IOException)
        {
            throw new CardGenerationException(GenerationFailure.Unavailable, NotRunningMessage, e);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            throw new CardGenerationException(GenerationFailure.InvalidResponse, LlmCardGenerator.UnusableMessage, e);
        }
    }

    private sealed record ModelList(List<ModelEntry>? Models);

    private sealed record ModelEntry(string? Name, string? RemoteModel, string? RemoteHost, long? Size, ModelDetails? Details);

    private sealed record ModelDetails(string? ParameterSize, string? QuantizationLevel);

    private sealed record ChatReply(ChatMessage? Message, string? DoneReason, int PromptEvalCount, int EvalCount);

    private sealed record ChatMessage(string? Content);
}
