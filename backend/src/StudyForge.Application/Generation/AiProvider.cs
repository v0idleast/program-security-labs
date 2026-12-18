namespace StudyForge.Application.Generation;

/// <summary>Configured source of generated cards (<c>Ai:Provider</c>).</summary>
public enum AiProvider
{
    /// <summary>Local model through Ollama (default).</summary>
    Ollama,

    /// <summary>No AI; rules only.</summary>
    RuleBased,

    /// <summary>Anthropic Claude API; also needs <c>Ai:Claude:Enabled</c> and a key.</summary>
    Claude,
}
