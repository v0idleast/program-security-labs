namespace StudyForge.Application.Generation;

/// <summary>Optional Claude provider (<c>Ai:Claude</c>). The key comes only from the <c>ANTHROPIC_API_KEY</c> environment variable.</summary>
public sealed class ClaudeSettings
{
    /// <summary>Must be switched on explicitly; a key alone does not activate the paid provider.</summary>
    public bool Enabled { get; set; }

    /// <summary>Model id.</summary>
    public string Model { get; set; } = "claude-opus-5-5";

    /// <summary>Most answer tokens per request.</summary>
    public int MaxOutputTokens { get; set; } = 8000;

    /// <summary>Time limit of one request.</summary>
    public int RequestTimeoutSeconds { get; set; } = 120;
}
