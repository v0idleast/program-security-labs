namespace StudyForge.Domain.Generation;

/// <summary>What the student asked for when starting a generation.</summary>
public enum RequestedGenerator
{
    /// <summary>The configured AI model, with rules as the fallback.</summary>
    Auto,

    /// <summary>Rules only; the AI model is not used.</summary>
    RuleBased,
}
