using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>The configured AI provider and its approved models.</summary>
public interface IAiModelCatalog
{
    /// <summary>The provider; <see cref="GenerationProvider.RuleBased"/> when AI is switched off.</summary>
    GenerationProvider Provider { get; }

    /// <summary>Approved models, without asking the service; empty for rules.</summary>
    IReadOnlyList<AiModelInfo> Models { get; }

    /// <summary>Largest passage (estimated tokens) the model can read.</summary>
    int MaxPassageTokens { get; }

    /// <summary>Asks the service what is available; never throws for an unreachable service.</summary>
    Task<AiAvailability> CheckAsync(CancellationToken cancellationToken);
}
