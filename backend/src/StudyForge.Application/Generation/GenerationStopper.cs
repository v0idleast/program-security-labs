using StudyForge.Application.Abstractions;
using StudyForge.Application.Cards;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>
/// Ends a generation job early: for the student who cancels it, for an administrator who blocks the account, and for the worker.
/// The caller saves the change and interrupts the model request afterwards (<see cref="IGenerationQueue.Interrupt"/>).
/// </summary>
public sealed class GenerationStopper(IGenerationJobRepository jobs, IDocumentRepository documents, ICardRepository cards, IClock clock)
{
    /// <summary>Cancels a waiting or running job and releases its material. Drafts saved so far are kept.</summary>
    /// <exception cref="Domain.Exceptions.InvalidStateTransitionException">The job has already finished.</exception>
    public async Task CancelAsync(GenerationJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        job.Cancel(clock.UtcNow);
        if (job.DocumentId is { } id && await documents.FindByIdAsync(id, cancellationToken) is { } document)
        {
            await ReleaseAsync(document, cancellationToken);
        }
    }

    /// <summary>Cancels the active job of an account, if there is one.</summary>
    /// <returns>The id of the cancelled job.</returns>
    public async Task<Guid?> CancelActiveAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await jobs.FindActiveByUserAsync(userId, cancellationToken) is not { } job)
        {
            return null;
        }

        await CancelAsync(job, cancellationToken);
        return job.Id;
    }

    /// <summary>Marks a material as no longer generating.</summary>
    public async Task ReleaseAsync(Document document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Status == DocumentStatus.Generating)
        {
            document.AbortGeneration(await cards.AnyFromDocumentAsync(document.Id, cancellationToken), clock.UtcNow);
        }
    }
}
