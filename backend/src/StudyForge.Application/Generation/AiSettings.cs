using StudyForge.Domain.Documents;

namespace StudyForge.Application.Generation;

/// <summary>Card-generation settings; bound from the <c>Ai</c> configuration section. Contains no secrets.</summary>
public sealed class AiSettings
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "Ai";

    /// <summary>Which generator is used.</summary>
    public AiProvider Provider { get; set; } = AiProvider.Ollama;

    /// <summary>AI cards per student and UTC day, unless the account has its own limit.</summary>
    public int DailyCardQuota { get; set; } = 200;

    /// <summary>Most cards in one generation.</summary>
    public int MaxCardsPerJob { get; set; } = 30;

    /// <summary>Most cards in one model request.</summary>
    public int MaxCardsPerRequest { get; set; } = 5;

    /// <summary>Neighbouring chunks are merged up to this many (estimated) tokens.</summary>
    public int PassageTokens { get; set; } = 800;

    /// <summary>How often a job may be interrupted without progress before it fails.</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>After this many seconds without work the worker looks for unfinished jobs in the database.</summary>
    public int IdleSweepSeconds { get; set; } = 30;

    /// <summary>Local model settings.</summary>
    public OllamaSettings Ollama { get; set; } = new();

    /// <summary>Optional cloud model settings.</summary>
    public ClaudeSettings Claude { get; set; } = new();

    /// <summary>Returns what is wrong with the settings, or <c>null</c>.</summary>
    public string? Validate()
    {
        if (DailyCardQuota < 0 || MaxCardsPerJob is < 1 or > 100 || MaxCardsPerRequest is < 1 or > 10 || PassageTokens < TextChunker.MinMaxTokens
            || MaxAttempts < 1 || IdleSweepSeconds < 1)
        {
            return "Ai settings are out of range (MaxCardsPerJob 1-100, MaxCardsPerRequest 1-10, PassageTokens >= 100, DailyCardQuota >= 0, MaxAttempts and IdleSweepSeconds >= 1).";
        }

        return Ollama.Validate();
    }
}
