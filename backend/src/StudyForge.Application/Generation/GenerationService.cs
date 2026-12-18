using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Documents;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>
/// Card-generation use cases of the signed-in student: start a job for one of their documents, follow it,
/// cancel it, and see whether AI is available. The work itself is done by <see cref="GenerationProcessor"/>.
/// </summary>
public sealed class GenerationService(
    IGenerationJobRepository jobs,
    IDocumentRepository documents,
    IDeckRepository decks,
    GenerationStopper stopper,
    IGenerationQueue queue,
    IAiModelCatalog catalog,
    AiQuotaService quota,
    AiSettings settings,
    AuditTrail audit,
    ICurrentUser currentUser,
    IClock clock)
{
    /// <summary>Shown when the student already has a job.</summary>
    public const string AlreadyActiveMessage = "Cards are already being generated for you. Wait until that is finished, or cancel it.";

    private const int CancelAttempts = 5;

    /// <summary>Queues a generation job for one of the caller's documents.</summary>
    /// <exception cref="EntityNotFoundException">No such document of the caller.</exception>
    /// <exception cref="RequestValidationException">Count, kinds or model are not allowed.</exception>
    /// <exception cref="ConflictException">The caller already has an active job.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is archived or the text is not ready.</exception>
    public async Task<GenerationJobDto> StartAsync(Guid documentId, GenerateCardsRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (document, deck) = await GetOwnedDocumentAsync(documentId, cancellationToken);
        deck.EnsureCardsCanBeChanged();
        var (provider, model) = Validate(request);

        // A partial unique index on active jobs backs this check up against simultaneous requests.
        if (await jobs.FindActiveByUserAsync(currentUser.UserId, cancellationToken) is not null)
        {
            throw new ConflictException(AlreadyActiveMessage);
        }

        var now = clock.UtcNow;
        document.StartGeneration(now);
        var job = GenerationJob.Create(document.Id, currentUser.UserId, request.Count, request.Kinds!, request.Generator, provider, model, now);
        jobs.Add(job);
        audit.Record(
            currentUser.UserId, AuditAction.GenerateCards, AuditTarget.GenerationJob, job.Id, $"{request.Count} cards requested, {model ?? "rule-based"}");
        await jobs.SaveChangesAsync(cancellationToken);
        queue.Enqueue(job.Id);
        return await ToDtoAsync(job, cancellationToken);
    }

    /// <summary>Returns one of the caller's jobs.</summary>
    /// <exception cref="EntityNotFoundException">No such job of the caller.</exception>
    public async Task<GenerationJobDto> GetAsync(Guid jobId, CancellationToken cancellationToken) =>
        await ToDtoAsync(await GetOwnedAsync(jobId, cancellationToken), cancellationToken);

    /// <summary>Returns the newest job of every document of a deck.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    public async Task<IReadOnlyList<GenerationJobDto>> ListByDeckAsync(Guid deckId, CancellationToken cancellationToken)
    {
        await DeckService.GetOwnedAsync(decks, currentUser.UserId, deckId, cancellationToken);
        var result = new List<GenerationJobDto>();
        foreach (var job in await jobs.ListLatestByDeckAsync(deckId, cancellationToken))
        {
            result.Add(await ToDtoAsync(job, cancellationToken));
        }

        return result;
    }

    /// <summary>Stops one of the caller's jobs; drafts saved so far are kept. Cancelling twice is harmless.</summary>
    /// <exception cref="EntityNotFoundException">No such job of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The job has already finished.</exception>
    public async Task<GenerationJobDto> CancelAsync(Guid jobId, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var job = await GetOwnedAsync(jobId, cancellationToken);
            if (job.Status == GenerationJobStatus.Cancelled)
            {
                return await ToDtoAsync(job, cancellationToken);
            }

            await stopper.CancelAsync(job, cancellationToken);
            try
            {
                await jobs.SaveChangesAsync(cancellationToken);
                queue.Interrupt(job.Id);
                return await ToDtoAsync(job, cancellationToken);
            }
            catch (ConflictException) when (attempt < CancelAttempts)
            {
                // The worker saved a step at the same moment: look at the job again.
            }
        }
    }

    /// <summary>Availability of AI, its models and the caller's daily limit.</summary>
    public async Task<AiStatusDto> GetStatusAsync(CancellationToken cancellationToken)
    {
        var availability = await catalog.CheckAsync(cancellationToken);
        var active = await jobs.FindActiveByUserAsync(currentUser.UserId, cancellationToken);
        return new AiStatusDto(
            catalog.Provider,
            availability.IsAvailable,
            availability.Reason,
            availability.Models,
            await quota.GetAsync(currentUser.UserId, cancellationToken),
            settings.MaxCardsPerJob,
            active?.Id);
    }

    private (GenerationProvider Provider, string? Model) Validate(GenerateCardsRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.Count < 1 || request.Count > settings.MaxCardsPerJob)
        {
            errors["count"] = [$"Ask for 1 to {settings.MaxCardsPerJob} cards."];
        }

        if (request.Kinds is null || request.Kinds.Count == 0 || request.Kinds.Any(k => !Enum.IsDefined(k)))
        {
            errors["kinds"] = ["Choose at least one card kind."];
        }

        if (!Enum.IsDefined(request.Generator))
        {
            errors["generator"] = ["Choose AI or rule-based cards."];
        }

        var useAi = request.Generator == RequestedGenerator.Auto && catalog.Provider != GenerationProvider.RuleBased;
        var model = useAi ? request.Model ?? catalog.Models.First(m => m.IsDefault).Name : null;
        if (model is not null && catalog.Models.All(m => m.Name != model))
        {
            errors["model"] = ["Choose one of the available models."];
        }

        return errors.Count == 0
            ? (useAi ? catalog.Provider : GenerationProvider.RuleBased, model)
            : throw new RequestValidationException(errors);
    }

    private async Task<GenerationJobDto> ToDtoAsync(GenerationJob job, CancellationToken cancellationToken)
    {
        var ahead = job.Status == GenerationJobStatus.Queued
            ? (await jobs.ListActiveAsync(cancellationToken)).Count(j => j.Id != job.Id && j.CreatedAt <= job.CreatedAt)
            : 0;
        return new GenerationJobDto(
            job.Id,
            job.DocumentId,
            job.Status,
            job.RequestedCount,
            job.Kinds,
            job.RequestedGenerator,
            job.Provider,
            job.Model,
            job.AiCards,
            job.RuleCards,
            job.DiscardedCards,
            job.FallbackReason,
            job.ErrorMessage,
            ahead,
            EstimateSecondsLeft(job),
            job.CreatedAt,
            job.StartedAt,
            job.FinishedAt);
    }

    /// <summary>Measured speed of this job once it has cards, else the typical speed of the model.</summary>
    private int? EstimateSecondsLeft(GenerationJob job)
    {
        if (!job.IsActive || job.AiStopped || catalog.Models.FirstOrDefault(m => m.Name == job.Model) is not { } model)
        {
            return null;
        }

        var perCard = job.AiCards > 0 && job.StartedAt is { } started
            ? (clock.UtcNow - started).TotalSeconds / job.AiCards
            : (model.SecondsPerCardFast + model.SecondsPerCardSlow) / 2;
        return (int)Math.Ceiling(perCard * job.RemainingCards);
    }

    private async Task<GenerationJob> GetOwnedAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var job = await jobs.FindByIdAsync(jobId, cancellationToken);
        return job is not null && job.UserId == currentUser.UserId
            ? job
            : throw new EntityNotFoundException(nameof(GenerationJob), jobId);
    }

    private async Task<(Document Document, Deck Deck)> GetOwnedDocumentAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var document = await documents.FindByIdAsync(documentId, cancellationToken);
        var deck = document is null ? null : await decks.FindByIdAsync(document.DeckId, cancellationToken);
        return document is not null && deck is not null && deck.IsOwnedBy(currentUser.UserId)
            ? (document, deck)
            : throw new EntityNotFoundException(nameof(Document), documentId);
    }
}
