using StudyForge.Application.Abstractions;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Documents;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>
/// Runs generation jobs for the background worker, one step at a time. A step generates a few cards from one
/// passage and saves them as drafts together with the job's progress in one transaction. Because every step starts
/// from the database, progress is visible at once, a restart continues with the next step and nothing is duplicated.
/// </summary>
public sealed class GenerationProcessor(
    IGenerationJobRepository jobs,
    IDocumentRepository documents,
    IDeckRepository decks,
    IChunkRepository chunks,
    ICardRepository cards,
    ICardGenerator generator,
    IAiModelCatalog catalog,
    AiQuotaService quota,
    IAiQuotaStore accounts,
    GenerationStopper stopper,
    AiSettings settings,
    IClock clock)
{
    /// <summary>Shown when a job was interrupted too often.</summary>
    public const string InterruptedMessage = "Generating was interrupted several times. Drafts made so far are kept; you can start again.";

    /// <summary>Shown when the material was deleted.</summary>
    public const string DeletedMessage = "The material was deleted.";

    /// <summary>Shown when rules found nothing.</summary>
    public const string NoRuleCardsMessage = "The rule-based generator found no new definitions in this text, so it could not make any cards.";

    /// <summary>Shown when the AI delivered nothing new.</summary>
    public const string NoAiCardsMessage = "The AI model did not produce any new, usable cards from this text.";

    /// <summary>
    /// Finds unfinished work after a start or an idle period: running jobs go back to the queue (or fail after too many
    /// attempts), and documents still marked as generating without a job are released.
    /// </summary>
    /// <returns>Ids of all queued jobs, oldest first.</returns>
    public async Task<IReadOnlyList<Guid>> RecoverAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var active = await jobs.ListActiveAsync(cancellationToken);
        foreach (var job in active.Where(j => j.Status == GenerationJobStatus.Running))
        {
            if (job.Attempts >= settings.MaxAttempts)
            {
                job.Fail(InterruptedMessage, now);
            }
            else
            {
                job.Requeue(now);
            }
        }

        var busy = active.Where(j => j.IsActive).Select(j => j.DocumentId).ToHashSet();
        foreach (var document in await documents.ListByStatusAsync(DocumentStatus.Generating, cancellationToken))
        {
            if (!busy.Contains(document.Id))
            {
                await stopper.ReleaseAsync(document, cancellationToken);
            }
        }

        await jobs.SaveChangesAsync(cancellationToken);
        return [.. active.Where(j => j.IsActive).Select(j => j.Id)];
    }

    /// <summary>Runs the next step of a job.</summary>
    /// <param name="jobId">The job.</param>
    /// <param name="interrupt">Cancelled when the student cancels the job or the application stops.</param>
    /// <param name="stopping">Cancelled when the application stops; the job then goes back to the queue.</param>
    /// <returns>Whether the job needs another step.</returns>
    /// <exception cref="OperationCanceledException">The application is stopping.</exception>
    public async Task<bool> RunStepAsync(Guid jobId, CancellationToken interrupt, CancellationToken stopping)
    {
        var job = await jobs.FindByIdAsync(jobId, stopping);
        if (job is null || !job.IsActive)
        {
            return false;
        }

        try
        {
            return await RunStepAsync(job, interrupt);
        }
        catch (ConflictException)
        {
            return false; // cancelled, or the material was deleted, while this step was running
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            await RequeueAsync(job);
            throw;
        }
        catch (OperationCanceledException) when (interrupt.IsCancellationRequested)
        {
            return false; // cancelled by the student, who has already saved the new state
        }
    }

    private async Task<bool> RunStepAsync(GenerationJob job, CancellationToken cancellationToken)
    {
        var document = job.DocumentId is { } id ? await documents.FindByIdAsync(id, cancellationToken) : null;
        var deck = document is null ? null : await decks.FindByIdAsync(document.DeckId, cancellationToken);
        if (document is null || deck is null)
        {
            job.Fail(DeletedMessage, clock.UtcNow);
            await jobs.SaveChangesAsync(cancellationToken);
            return false;
        }

        // Blocking cancels the active job itself; this catches one that was being started at that moment.
        if (deck.IsArchived || await accounts.IsBlockedAsync(job.UserId, cancellationToken))
        {
            return await CancelAsync(job, cancellationToken);
        }

        var sourceChunks = await chunks.ListByDocumentAsync(document.Id, cancellationToken);
        var existing = await cards.ListByDeckAsync(deck.Id, null, cancellationToken);
        var passages = PassageBuilder.Build(sourceChunks, settings.PassageTokens, catalog.MaxPassageTokens);
        if (job.Status == GenerationJobStatus.Queued)
        {
            job.Start(LeastUsed(passages, existing), clock.UtcNow);
            await jobs.SaveChangesAsync(cancellationToken);
        }

        if (passages.Count == 0)
        {
            return await FinishAsync(job, document, cancellationToken);
        }

        var useAi = await DecideAiAsync(job, cancellationToken);
        var plan = new GenerationPlan(passages, job.Kinds, job.RequestedCount, job.FirstPassage, settings.MaxCardsPerRequest);
        var step = plan.StepAt(job.NextStep, job.RemainingCards);
        if (step is null && (useAi.Allowed || job.RemainingCards == 0))
        {
            return await FinishAsync(job, document, cancellationToken);
        }

        var request = useAi.Allowed
            ? AiRequest(job, step!, passages[step!.PassageIndex], Math.Min(step.Count, useAi.CardsLeft), existing)
            : RulesForTheRest(job, sourceChunks);
        var result = await generator.GenerateAsync(request, cancellationToken);
        if (!await jobs.IsDeckWritableAsync(deck.Id, cancellationToken))
        {
            return await CancelAsync(job, cancellationToken);
        }

        Save(job, deck.Id, result, existing, useAi.Allowed ? request.Count : job.RemainingCards);
        return job.RemainingCards == 0 || !useAi.Allowed
            ? await FinishAsync(job, document, cancellationToken)
            : await ContinueAsync(cancellationToken);
    }

    private async Task<bool> ContinueAsync(CancellationToken cancellationToken)
    {
        await jobs.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>Whether this step may use the AI. Notes the reason when the student wanted AI but rules must take over.</summary>
    private async Task<(bool Allowed, int CardsLeft)> DecideAiAsync(GenerationJob job, CancellationToken cancellationToken)
    {
        if (job.Provider == GenerationProvider.RuleBased || job.AiStopped)
        {
            return (false, 0);
        }

        var today = await quota.GetAsync(job.UserId, cancellationToken);
        if (today.Remaining == 0)
        {
            job.NoteFallback($"Your daily limit of {today.Limit} AI cards is used up.", stopAi: true, clock.UtcNow);
        }

        return (today.Remaining > 0, today.Remaining);
    }

    private static CardGenerationRequest AiRequest(GenerationJob job, GenerationStep step, Passage passage, int count, IReadOnlyList<Card> existing)
    {
        var chunkIds = passage.Sections.Select(s => s.ChunkId).ToHashSet();
        var usedBefore = existing.Any(c => c.CreatedAt < job.CreatedAt && c.ChunkId is { } id && chunkIds.Contains(id)) ? 1 : 0;
        var seed = (BitConverter.ToInt32(job.Id.ToByteArray()) ^ (job.NextStep * 7919)) & 0x3FFFFFFF;
        return new CardGenerationRequest(passage, [step.Kind], count, UseAi: true, job.Model, seed, step.Repeat + usedBefore);
    }

    /// <summary>Rules are instant, so one step covers the whole document.</summary>
    private static CardGenerationRequest RulesForTheRest(GenerationJob job, IReadOnlyList<Chunk> sourceChunks) =>
        new(new Passage([.. sourceChunks.Select(c => new PassageSection(c.Id, c.Heading, c.Text))]), job.Kinds, job.RemainingCards, UseAi: false);

    private static int LeastUsed(IReadOnlyList<Passage> passages, IReadOnlyList<Card> existing)
    {
        var used = existing.Where(c => c.ChunkId is not null).GroupBy(c => c.ChunkId!.Value).ToDictionary(g => g.Key, g => g.Count());
        return passages.Count == 0
            ? 0
            : Enumerable.Range(0, passages.Count).MinBy(i => passages[i].Sections.Sum(s => used.GetValueOrDefault(s.ChunkId)));
    }

    private void Save(GenerationJob job, Guid deckId, CardGenerationResult result, IReadOnlyList<Card> existing, int limit)
    {
        var now = clock.UtcNow;
        var isRules = result.Provider == GenerationProvider.RuleBased;
        var known = existing.Select(CardFingerprint.Of).ToList();
        var fresh = new List<Card>();
        foreach (var generated in result.Cards)
        {
            var card = generated.Content.CreateCard(deckId, isRules ? CardOrigin.Rule : CardOrigin.Ai, generated.Explanation, now);
            var fingerprint = CardFingerprint.Of(card);
            if (!known.Exists(fingerprint.IsDuplicateOf))
            {
                card.SetSource(result.Provider, result.Model, generated.ChunkId);
                known.Add(fingerprint);
                fresh.Add(card);
            }
        }

        // Rules return every candidate: take them evenly from the whole text. Those left over are not "discarded" cards.
        var duplicates = result.Cards.Count - fresh.Count;
        var chosen = fresh.Count <= limit ? fresh : [.. Enumerable.Range(0, limit).Select(i => fresh[(int)((long)i * fresh.Count / limit)])];
        chosen.ForEach(cards.Add);
        job.RecordStep(
            isRules ? 0 : chosen.Count, isRules ? chosen.Count : 0, result.Discarded + (isRules ? 0 : duplicates), result.InputTokens, result.OutputTokens, now);
        if (result.Failure is { } failure)
        {
            job.NoteFallback(failure.Message, failure.AffectsWholeJob, now);
        }
    }

    private async Task<bool> FinishAsync(GenerationJob job, Document document, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        if (job.TotalCards > 0)
        {
            job.Complete(now);
            document.CompleteGeneration(now);
        }
        else
        {
            var usedRules = job.Provider == GenerationProvider.RuleBased || job.AiStopped;
            job.Fail(usedRules ? $"{job.FallbackReason} {NoRuleCardsMessage}".Trim() : NoAiCardsMessage, now);
            await stopper.ReleaseAsync(document, cancellationToken);
        }

        await jobs.SaveChangesAsync(cancellationToken);
        return false;
    }

    private async Task<bool> CancelAsync(GenerationJob job, CancellationToken cancellationToken)
    {
        await stopper.CancelAsync(job, cancellationToken);
        await jobs.SaveChangesAsync(cancellationToken);
        return false;
    }

    private async Task RequeueAsync(GenerationJob job)
    {
        try
        {
            if (job.Status == GenerationJobStatus.Running)
            {
                job.Requeue(clock.UtcNow);
                await jobs.SaveChangesAsync(CancellationToken.None);
            }
        }
        catch (ConflictException)
        {
            // Cancelled at the same moment.
        }
    }
}
