using System.Diagnostics;
using Microsoft.Extensions.Logging;
using StudyForge.Application.Generation;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Infrastructure.Generation;

/// <summary>Generates cards with a local model through Ollama, one request at a time.</summary>
public sealed class OllamaCardGenerator(OllamaClient client, AiSettings settings, ILogger<OllamaCardGenerator> logger) : LlmCardGenerator, IDisposable
{
    private const double BaseTemperature = 0.2;
    private const double TemperaturePerVariation = 0.2;
    private const double MaxTemperature = 0.8;

    private readonly SemaphoreSlim _oneAtATime = new(1, 1);

    protected override GenerationProvider Provider => GenerationProvider.Ollama;

    protected override TokenBudget Budget => settings.Ollama.Budget;

    public void Dispose() => _oneAtATime.Dispose();

    protected override async Task<string> PrepareAsync(CardGenerationRequest request, CancellationToken cancellationToken)
    {
        var model = request.Model ?? settings.Ollama.Model;
        // Checked again here: the configuration may have changed since the job was queued.
        if (settings.Ollama.ApprovedModels.All(m => m.Name != model) || (await client.ListLocalModelsAsync(cancellationToken)).All(m => m.Name != model))
        {
            throw OllamaClient.ModelMissing(model);
        }

        await client.UnloadOthersAsync(model, cancellationToken);
        return model;
    }

    protected override async Task<LlmReply> SendAsync(CardPrompt prompt, string model, CardGenerationRequest request, CancellationToken cancellationToken)
    {
        await _oneAtATime.WaitAsync(cancellationToken);
        var started = Stopwatch.GetTimestamp();
        try
        {
            var temperature = Math.Min(MaxTemperature, BaseTemperature + (TemperaturePerVariation * request.Variation));
            var reply = await client.ChatAsync(model, prompt, temperature, request.Seed, cancellationToken);
            logger.LogInformation(
                "{Model} answered {Count} {Kind} card(s) in {Seconds:F1} s ({Input} + {Output} tokens)",
                model,
                prompt.Count,
                request.Kind,
                Stopwatch.GetElapsedTime(started).TotalSeconds,
                reply.InputTokens,
                reply.OutputTokens);
            return reply;
        }
        catch (CardGenerationException e)
        {
            logger.LogWarning(e, "{Model} failed after {Seconds:F1} s: {Failure}", model, Stopwatch.GetElapsedTime(started).TotalSeconds, e.Failure);
            throw;
        }
        finally
        {
            _oneAtATime.Release();
        }
    }
}
