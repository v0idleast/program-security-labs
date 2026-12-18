using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace StudyForge.Infrastructure.Persistence;

/// <summary>Runs <see cref="DatabaseCleanup"/> after the start and then once a day.</summary>
public sealed class DatabaseCleanupWorker(IServiceScopeFactory scopeFactory, ILogger<DatabaseCleanupWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                await RunAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var (entries, tokens) = await scope.ServiceProvider.GetRequiredService<DatabaseCleanup>().RunAsync(stoppingToken);
            if (entries + tokens > 0)
            {
                logger.LogInformation("Deleted {Entries} old audit entries and {Tokens} expired sessions", entries, tokens);
            }
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not clean up the database; trying again tomorrow");
        }
    }
}
