namespace StudyForge.Application.Generation;

/// <summary>A local model students may choose (<c>Ai:Ollama:Models</c>).</summary>
public sealed class OllamaModelSettings
{
    /// <summary>Ollama name with tag, e.g. <c>qwen3:8b</c>.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Name shown in the UI; the model name when empty.</summary>
    public string? Label { get; set; }

    /// <summary>One line shown next to the choice.</summary>
    public string? Description { get; set; }

    /// <summary>Typical seconds per card for English text, for the waiting-time estimate.</summary>
    public double SecondsPerCardFast { get; set; } = 5;

    /// <summary>Typical seconds per card for Ukrainian text (more tokens per word).</summary>
    public double SecondsPerCardSlow { get; set; } = 10;
}
