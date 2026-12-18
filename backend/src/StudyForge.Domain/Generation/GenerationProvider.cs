namespace StudyForge.Domain.Generation;

/// <summary>What actually wrote a generated card.</summary>
public enum GenerationProvider
{
    /// <summary>A language model running locally in Ollama.</summary>
    Ollama,

    /// <summary>The optional Anthropic Claude API (off unless the server owner enables it).</summary>
    Claude,

    /// <summary>The deterministic rule-based generator; no AI involved.</summary>
    RuleBased,
}
