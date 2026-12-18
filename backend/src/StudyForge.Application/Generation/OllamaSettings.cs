using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>Local model settings (<c>Ai:Ollama</c>).</summary>
public sealed class OllamaSettings
{
    /// <summary>Ollama address; only this computer is allowed, so lecture text cannot leave it.</summary>
    public string BaseUrl { get; set; } = "http://127.0.0.1:11434";

    /// <summary>Default model.</summary>
    public string Model { get; set; } = "qwen3:8b";

    /// <summary>Models students may choose; empty means only <see cref="Model"/>.</summary>
    public List<OllamaModelSettings> Models { get; set; } = [];

    /// <summary>Context window sent with every request (Ollama's own default is too small).</summary>
    public int ContextTokens { get; set; } = 8192;

    /// <summary>Most answer tokens per request.</summary>
    public int MaxOutputTokens { get; set; } = 2048;

    /// <summary>Time limit of one request, including loading the model.</summary>
    public int RequestTimeoutSeconds { get; set; } = 180;

    /// <summary>How long Ollama keeps the model in memory after a request.</summary>
    public string KeepAlive { get; set; } = "5m";

    /// <summary>Context budget of one request.</summary>
    public TokenBudget Budget => new(ContextTokens, MaxOutputTokens);

    /// <summary>The approved models, always including the default one.</summary>
    public IReadOnlyList<OllamaModelSettings> ApprovedModels =>
        Models.Exists(m => m.Name == Model) ? Models : [new OllamaModelSettings { Name = Model }, .. Models];

    /// <summary>Returns what is wrong with the settings, or <c>null</c>.</summary>
    public string? Validate()
    {
        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || !uri.IsLoopback)
        {
            return "Ai:Ollama:BaseUrl must be a http(s) address on this computer (localhost), so lecture text never leaves it.";
        }

        foreach (var model in ApprovedModels)
        {
            if (string.IsNullOrWhiteSpace(model.Name) || model.Name.Length > GenerationJob.ModelMaxLength || IsCloudModel(model.Name))
            {
                return $"Ai:Ollama model '{model.Name}' is not allowed: give the name of a local model (cloud models are refused).";
            }
        }

        if (RequestTimeoutSeconds < 1 || MaxOutputTokens < 256 || Budget.MaxPassageTokens < TextChunker.MinMaxTokens)
        {
            return "Ai:Ollama limits are out of range: ContextTokens must leave room for instructions, a passage and MaxOutputTokens (>= 256).";
        }

        return null;
    }

    /// <summary>Whether an Ollama model name refers to a model hosted by Ollama's cloud service.</summary>
    public static bool IsCloudModel(string name) =>
        name.EndsWith("-cloud", StringComparison.OrdinalIgnoreCase) || name.EndsWith(":cloud", StringComparison.OrdinalIgnoreCase);
}
