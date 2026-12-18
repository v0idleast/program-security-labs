using StudyForge.Application.Abstractions;
using StudyForge.Domain.Auditing;

namespace StudyForge.Application.Auditing;

/// <summary>Writes and reads the audit log.</summary>
public sealed class AuditTrail(IAuditLog log, IClock clock)
{
    /// <summary>
    /// The same refusal is noted once in this time. Otherwise anybody could fill the log by repeating a forbidden request.
    /// </summary>
    public static readonly TimeSpan RepeatedDenialPause = TimeSpan.FromMinutes(1);

    /// <summary>Notes an action that the caller is about to save; the entry is stored in the same transaction.</summary>
    /// <param name="actorId">Who acts; <c>null</c> for the server itself.</param>
    /// <param name="action">What is done.</param>
    /// <param name="target">Kind of object it is done to.</param>
    /// <param name="targetId">Id of that object.</param>
    /// <param name="details">Short explanation without private content.</param>
    public void Record(Guid? actorId, AuditAction action, AuditTarget target, Guid targetId, string? details = null) =>
        log.Add(AuditEntry.Create(actorId, action, AuditOutcome.Success, target, targetId, details, clock.UtcNow));

    /// <summary>Stores that an action was refused, unless the same refusal was stored within <see cref="RepeatedDenialPause"/>.</summary>
    /// <param name="actorId">Who tried it.</param>
    /// <param name="action">What was tried.</param>
    /// <param name="target">Kind of object.</param>
    /// <param name="targetId">Id of that object.</param>
    /// <param name="reason">Why it was refused.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="isLimited">The caller already limits how often this can happen, so every refusal is stored.</param>
    public async Task RecordDeniedAsync(
        Guid? actorId, AuditAction action, AuditTarget target, Guid targetId, string reason, CancellationToken cancellationToken, bool isLimited = false)
    {
        if (!isLimited && await log.HasDeniedSinceAsync(actorId, action, targetId, reason, clock.UtcNow - RepeatedDenialPause, cancellationToken))
        {
            return;
        }

        log.Add(AuditEntry.Create(actorId, action, AuditOutcome.Denied, target, targetId, reason, clock.UtcNow));
        await log.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Returns one page of the log, newest first.</summary>
    public Task<PagedResult<AuditEntryDto>> SearchAsync(AuditQuery query, CancellationToken cancellationToken) =>
        log.SearchAsync(query, cancellationToken);
}
