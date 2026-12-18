using StudyForge.Domain.Cards;
using StudyForge.Domain.Common;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Generation;

/// <summary>
/// One request to generate cards from a document. The background worker runs it step by step and saves the
/// drafts of every step together with the progress, so an interrupted job continues where it stopped.
/// </summary>
/// <remarks>
/// <code>
/// Queued ─Start→ Running ─Complete→ Succeeded | FallbackUsed
///                Running ─Requeue (worker stopped)→ Queued
/// Queued | Running ─Fail→ Failed          Queued | Running ─Cancel→ Cancelled
/// </code>
/// </remarks>
public sealed class GenerationJob : AuditableEntity
{
    /// <summary>Maximum length of <see cref="Model"/>.</summary>
    public const int ModelMaxLength = 100;

    /// <summary>Maximum length of <see cref="FallbackReason"/> and <see cref="ErrorMessage"/>.</summary>
    public const int MessageMaxLength = 500;

    private List<CardKind> _kinds = [];

    private GenerationJob()
    {
    }

    /// <summary>Source document; <c>null</c> once it is deleted (the job stays for the daily quota and statistics).</summary>
    public Guid? DocumentId { get; private set; }

    /// <summary>Student who asked for the cards.</summary>
    public Guid UserId { get; private set; }

    /// <summary>How many cards the student asked for.</summary>
    public int RequestedCount { get; private set; }

    /// <summary>Card kinds the student asked for, without repeats.</summary>
    public IReadOnlyList<CardKind> Kinds => _kinds;

    /// <summary>AI (with fallback) or rules only.</summary>
    public RequestedGenerator RequestedGenerator { get; private set; }

    /// <summary>Provider chosen at the start (what wrote each single card is stored on the card).</summary>
    public GenerationProvider Provider { get; private set; }

    /// <summary>Model chosen at the start; <c>null</c> for rules.</summary>
    public string? Model { get; private set; }

    /// <summary>Current state.</summary>
    public GenerationJobStatus Status { get; private set; }

    /// <summary>Index of the next step of the <see cref="GenerationPlan"/> (the resume point).</summary>
    public int NextStep { get; private set; }

    /// <summary>Passage the plan starts with, so that "generate more" continues with text not used yet.</summary>
    public int FirstPassage { get; private set; }

    /// <summary>Drafts written by the AI model.</summary>
    public int AiCards { get; private set; }

    /// <summary>Drafts written by the rule-based generator.</summary>
    public int RuleCards { get; private set; }

    /// <summary>Generated cards that were dropped as invalid or duplicate.</summary>
    public int DiscardedCards { get; private set; }

    /// <summary>The AI is not used for the rest of this job.</summary>
    public bool AiStopped { get; private set; }

    /// <summary>Why rules were used instead of the AI (first reason wins).</summary>
    public string? FallbackReason { get; private set; }

    /// <summary>Why the job failed.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Prompt tokens used.</summary>
    public int InputTokens { get; private set; }

    /// <summary>Answer tokens used.</summary>
    public int OutputTokens { get; private set; }

    /// <summary>How often the job was started without finishing a step since.</summary>
    public int Attempts { get; private set; }

    /// <summary>When the worker first picked the job up.</summary>
    public DateTimeOffset? StartedAt { get; private set; }

    /// <summary>When the job reached a final state.</summary>
    public DateTimeOffset? FinishedAt { get; private set; }

    /// <summary>Concurrency token: the worker and a cancelling student must not overwrite each other.</summary>
    public int Version { get; private set; }

    /// <summary>Whether the job is waiting or running.</summary>
    public bool IsActive => Status is GenerationJobStatus.Queued or GenerationJobStatus.Running;

    /// <summary>Drafts saved so far.</summary>
    public int TotalCards => AiCards + RuleCards;

    /// <summary>Cards still missing.</summary>
    public int RemainingCards => Math.Max(0, RequestedCount - TotalCards);

    /// <summary>Creates a queued job.</summary>
    /// <exception cref="DomainValidationException">No card kind, or a count below 1.</exception>
    public static GenerationJob Create(
        Guid documentId,
        Guid userId,
        int requestedCount,
        IEnumerable<CardKind> kinds,
        RequestedGenerator requestedGenerator,
        GenerationProvider provider,
        string? model,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        if (documentId == Guid.Empty || userId == Guid.Empty)
        {
            throw new ArgumentException("A generation job needs a document and a user.", nameof(documentId));
        }

        if (requestedCount < 1)
        {
            throw new DomainValidationException("count", "Ask for at least one card.");
        }

        var distinct = kinds.Distinct().ToList();
        if (distinct.Count == 0 || !distinct.TrueForAll(Enum.IsDefined))
        {
            throw new DomainValidationException("kinds", "Choose at least one card kind.");
        }

        var job = new GenerationJob
        {
            DocumentId = documentId,
            UserId = userId,
            RequestedCount = requestedCount,
            _kinds = distinct,
            RequestedGenerator = requestedGenerator,
            Provider = provider,
            Model = Guard.OptionalText(model, "model", ModelMaxLength),
            Status = GenerationJobStatus.Queued,
        };
        job.MarkCreated(now);
        return job;
    }

    /// <summary>The worker picks the job up: <c>Queued → Running</c>; counts the attempt.</summary>
    /// <param name="firstPassage">Where the plan starts; only used the first time.</param>
    /// <param name="now">Current time (UTC).</param>
    public void Start(int firstPassage, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(firstPassage);
        MoveTo(GenerationJobStatus.Running, now, nameof(Start), GenerationJobStatus.Queued);
        Attempts++;
        if (StartedAt is null)
        {
            StartedAt = now;
            FirstPassage = firstPassage;
        }
    }

    /// <summary>Records a finished step whose drafts are saved in the same transaction.</summary>
    public void RecordStep(int aiCards, int ruleCards, int discarded, int inputTokens, int outputTokens, DateTimeOffset now)
    {
        Ensure(nameof(RecordStep), GenerationJobStatus.Running);
        AiCards += aiCards;
        RuleCards += ruleCards;
        DiscardedCards += discarded;
        InputTokens += inputTokens;
        OutputTokens += outputTokens;
        NextStep++;
        Attempts = 1; // progress was made, so earlier interruptions do not count against the job any more
        Changed(now);
    }

    /// <summary>Remembers why rules replaced the AI; with <paramref name="stopAi"/> the AI is not tried again in this job.</summary>
    public void NoteFallback(string reason, bool stopAi, DateTimeOffset now)
    {
        Ensure(nameof(NoteFallback), GenerationJobStatus.Running);
        FallbackReason ??= Shorten(reason);
        AiStopped |= stopAi;
        Changed(now);
    }

    /// <summary>All steps done: <c>Running → Succeeded</c>, or <c>FallbackUsed</c> when the AI was replaced by rules.</summary>
    public void Complete(DateTimeOffset now) =>
        Finish(FallbackReason is null ? GenerationJobStatus.Succeeded : GenerationJobStatus.FallbackUsed, now, nameof(Complete), GenerationJobStatus.Running);

    /// <summary>The job cannot be finished: <c>Queued | Running → Failed</c>.</summary>
    public void Fail(string message, DateTimeOffset now)
    {
        Finish(GenerationJobStatus.Failed, now, nameof(Fail), GenerationJobStatus.Queued, GenerationJobStatus.Running);
        ErrorMessage = Shorten(message);
    }

    /// <summary>The worker stopped in the middle: <c>Running → Queued</c>; saved steps are kept.</summary>
    public void Requeue(DateTimeOffset now) => MoveTo(GenerationJobStatus.Queued, now, nameof(Requeue), GenerationJobStatus.Running);

    /// <summary>The student stops the job: <c>Queued | Running → Cancelled</c>; saved drafts are kept.</summary>
    public void Cancel(DateTimeOffset now) =>
        Finish(GenerationJobStatus.Cancelled, now, nameof(Cancel), GenerationJobStatus.Queued, GenerationJobStatus.Running);

    private static string Shorten(string message)
    {
        var text = message.Trim();
        return text.Length <= MessageMaxLength ? text : text[..(MessageMaxLength - 1)] + "…";
    }

    private void Finish(GenerationJobStatus target, DateTimeOffset now, string action, params GenerationJobStatus[] allowedFrom)
    {
        MoveTo(target, now, action, allowedFrom);
        FinishedAt = now;
    }

    private void MoveTo(GenerationJobStatus target, DateTimeOffset now, string action, params GenerationJobStatus[] allowedFrom)
    {
        Ensure(action, allowedFrom);
        Status = target;
        Changed(now);
    }

    private void Ensure(string action, params GenerationJobStatus[] allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new InvalidStateTransitionException(nameof(GenerationJob), Status.ToString(), action);
        }
    }

    private void Changed(DateTimeOffset now)
    {
        Version++;
        Touch(now);
    }
}
