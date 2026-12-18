using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StudyForge.Application.Generation;

namespace StudyForge.Infrastructure.Generation;

/// <summary>
/// Background service that runs generation jobs one at a time, separately from text extraction (a local model needs
/// minutes). Every step runs in its own DI scope. At start and whenever it has been idle for a while, it looks for
/// unfinished jobs in the database.
/// </summary>
/// <remarks>Assumes a single application instance: only this worker runs jobs.</remarks>
public sealed class CardGenerationWorker(
    GenerationQueue queue, IServiceScopeFactory scopeFactory, AiSettings settings, ILogger<CardGenerationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RecoverAsync(stoppingToken);
                while (await WaitForWorkAsync(stoppingToken))
                {
                    while (queue.TryRead(out var jobId))
                    {
                        await RunAsync(jobId, stoppingToken);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    /// <summary><c>false</c> when nothing arrived for the idle-sweep interval.</summary>
    private async Task<bool> WaitForWorkAsync(CancellationToken stoppingToken)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        idle.CancelAfter(TimeSpan.FromSeconds(settings.IdleSweepSeconds));
        try
        {
            return await queue.WaitToReadAsync(idle.Token);
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private async Task RecoverAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var queued = await scope.ServiceProvider.GetRequiredService<GenerationProcessor>().RecoverAsync(stoppingToken);
            foreach (var id in queued)
            {
                queue.Enqueue(id);
            }

            if (queued.Count > 0)
            {
                logger.LogInformation("Queued {Count} unfinished generation job(s) found in the database", queued.Count);
            }
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not recover unfinished generation jobs; new ones are still processed");
        }
    }

    private async Task RunAsync(Guid jobId, CancellationToken stoppingToken)
    {
        using var interrupt = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        queue.SetCurrent(jobId, interrupt);
        try
        {
            bool more;
            do
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                more = await scope.ServiceProvider.GetRequiredService<GenerationProcessor>().RunStepAsync(jobId, interrupt.Token, stoppingToken);
            }
            while (more);
            logger.LogInformation("Generation job {JobId} ended", jobId);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Stopping: generation job {JobId} returned to the queue", jobId);
            throw;
        }
        catch (Exception ex)
        {
            // The job stays "running" in the database; the next idle sweep retries or fails it.
            logger.LogError(ex, "Generation job {JobId} failed unexpectedly", jobId);
        }
        finally
        {
            queue.SetCurrent(Guid.Empty, null);
        }
    }
}
