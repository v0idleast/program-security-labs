using StudyForge.Application.Generation;
using StudyForge.Domain.Generation;

namespace StudyForge.Infrastructure.Generation;

/// <summary>Catalog for <c>Ai:Provider = RuleBased</c>: no AI at all.</summary>
internal sealed class NoAiCatalog(AiSettings settings) : IAiModelCatalog
{
    public const string Reason = "AI generation is turned off on this server.";

    public GenerationProvider Provider => GenerationProvider.RuleBased;

    public IReadOnlyList<AiModelInfo> Models => [];

    public int MaxPassageTokens => settings.Ollama.Budget.MaxPassageTokens;

    public Task<AiAvailability> CheckAsync(CancellationToken cancellationToken) => Task.FromResult(new AiAvailability(false, Reason, []));
}
