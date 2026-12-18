using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StudyForge.Application.Documents;

namespace StudyForge.Infrastructure.Documents;

/// <summary>
/// Background service that extracts and chunks uploaded documents one at a time. At start — and again
/// whenever the queue has been idle for <see cref="DocumentSettings.IdleSweepSeconds"/> — it recovers
/// documents that are waiting in the database but not in the in-memory queue (left by a previous run or
/// by a failed attempt). Each document is processed in its own DI scope (own database context), so one
/// failing document never stops the worker. On shutdown the current document goes back to the queue.
/// </summary>
/// <remarks>Assumes a single application instance: only this worker moves documents to Extracting.</remarks>
public sealed class DocumentProcessingWorker(
    DocumentProcessingQueue queue,
    IServiceScopeFactory scopeFactory,
    DocumentSettings settings,
    ILogger<DocumentProcessingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RecoverAsync(stoppingToken);
                await ProcessUntilIdleAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    /// <summary>Processes queued documents; returns after the queue has been empty for the idle-sweep interval.</summary>
    private async Task ProcessUntilIdleAsync(CancellationToken stoppingToken)
    {
        while (true)
        {
            using (var idle = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken))
            {
                idle.CancelAfter(TimeSpan.FromSeconds(settings.IdleSweepSeconds));
                try
                {
                    if (!await queue.WaitToReadAsync(idle.Token))
                    {
                        return;
                    }
                }
                catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
                {
                    return; // idle: time for a sweep
                }
            }

            while (queue.TryRead(out var documentId))
            {
                await ProcessAsync(documentId, stoppingToken);
            }
        }
    }

    private async Task RecoverAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var queued = await scope.ServiceProvider.GetRequiredService<DocumentProcessor>().RecoverAsync(stoppingToken);
            foreach (var id in queued)
            {
                queue.Enqueue(id);
            }

            if (queued.Count > 0)
            {
                logger.LogInformation("Queued {Count} waiting document(s) found in the database", queued.Count);
            }
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not recover unfinished documents; new uploads are still processed");
        }
    }

    private async Task ProcessAsync(Guid documentId, CancellationToken stoppingToken)
    {
        var started = TimeProvider.System.GetTimestamp();
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var status = await scope.ServiceProvider.GetRequiredService<DocumentProcessor>().ProcessAsync(documentId, stoppingToken);
            logger.LogInformation(
                "Document {DocumentId} processed: {Status} in {ElapsedMs} ms",
                documentId,
                status?.ToString() ?? "deleted",
                (long)TimeProvider.System.GetElapsedTime(started).TotalMilliseconds);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Stopping: document {DocumentId} returned to the queue", documentId);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Processing of document {DocumentId} failed unexpectedly", documentId);
        }
    }
}
