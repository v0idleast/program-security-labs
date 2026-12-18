using System.Threading.Channels;
using StudyForge.Application.Generation;

namespace StudyForge.Infrastructure.Generation;

/// <summary>In-memory queue of job ids between the API and <see cref="CardGenerationWorker"/>, plus the switch that interrupts the running job.</summary>
public sealed class GenerationQueue : IGenerationQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Lock _lock = new();
    private Guid _current;
    private CancellationTokenSource? _interrupt;

    public void Enqueue(Guid jobId) => _channel.Writer.TryWrite(jobId);

    public void Interrupt(Guid jobId)
    {
        lock (_lock)
        {
            if (_current == jobId)
            {
                _interrupt?.Cancel();
            }
        }
    }

    /// <summary>Waits until an id is available.</summary>
    public ValueTask<bool> WaitToReadAsync(CancellationToken cancellationToken) => _channel.Reader.WaitToReadAsync(cancellationToken);

    /// <summary>Takes the next id without waiting.</summary>
    public bool TryRead(out Guid jobId) => _channel.Reader.TryRead(out jobId);

    /// <summary>Marks a job as running (or none, with <c>null</c>), so <see cref="Interrupt"/> can reach it.</summary>
    internal void SetCurrent(Guid jobId, CancellationTokenSource? interrupt)
    {
        lock (_lock)
        {
            _current = jobId;
            _interrupt = interrupt;
        }
    }
}
