namespace StudyForge.Domain.Documents;

/// <summary>
/// Keeps prompts inside a model's context window. A local model server may silently cut a prompt that is too
/// long, so the length is checked before sending, with a safety factor: <see cref="TokenEstimator"/> is
/// about 1.5 times too low for Ukrainian.
/// </summary>
/// <param name="ContextTokens">Size of the context window (prompt plus answer).</param>
/// <param name="OutputTokens">Tokens reserved for the answer.</param>
public sealed record TokenBudget(int ContextTokens, int OutputTokens)
{
    /// <summary>Estimates are multiplied by this before they are compared with the window.</summary>
    public const double SafetyFactor = 1.6;

    /// <summary>Estimated tokens reserved for instructions and the answer schema.</summary>
    public const int InstructionTokens = 800;

    /// <summary>Largest passage (in estimated tokens) that still leaves room for instructions and answer.</summary>
    public int MaxPassageTokens => (int)((ContextTokens - OutputTokens) / SafetyFactor) - InstructionTokens;

    /// <summary>Whether a whole prompt fits.</summary>
    public bool Fits(string prompt) => (TokenEstimator.Estimate(prompt) * SafetyFactor) + OutputTokens <= ContextTokens;
}
