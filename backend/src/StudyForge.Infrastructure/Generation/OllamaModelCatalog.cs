using StudyForge.Application.Generation;
using StudyForge.Domain.Generation;

namespace StudyForge.Infrastructure.Generation;

/// <summary>The approved local models and whether Ollama has them.</summary>
public sealed class OllamaModelCatalog(OllamaClient client, AiSettings settings) : IAiModelCatalog
{
    public GenerationProvider Provider => GenerationProvider.Ollama;

    public IReadOnlyList<AiModelInfo> Models => Describe([]);

    public int MaxPassageTokens => settings.Ollama.Budget.MaxPassageTokens;

    public async Task<AiAvailability> CheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            var models = Describe(await client.ListLocalModelsAsync(cancellationToken));
            return models.Any(m => m.IsInstalled)
                ? new AiAvailability(true, null, models)
                : new AiAvailability(false, OllamaClient.ModelMissing(settings.Ollama.Model).Message, models);
        }
        catch (CardGenerationException e)
        {
            return new AiAvailability(false, e.Failure == GenerationFailure.Timeout ? OllamaClient.NotRunningMessage : e.Message, Models);
        }
    }

    private IReadOnlyList<AiModelInfo> Describe(IReadOnlyCollection<LocalModel> installed) =>
        [.. from approved in settings.Ollama.ApprovedModels
            let local = installed.FirstOrDefault(m => m.Name == approved.Name)
            select new AiModelInfo(
                approved.Name,
                string.IsNullOrWhiteSpace(approved.Label) ? approved.Name : approved.Label,
                approved.Description,
                approved.Name == settings.Ollama.Model,
                local is not null,
                approved.SecondsPerCardFast,
                approved.SecondsPerCardSlow,
                local?.SizeBytes,
                local?.Build)];
}
