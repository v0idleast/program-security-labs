using StudyForge.Domain.Auditing;

namespace StudyForge.Application.Auditing;

/// <summary>An audit entry as administrators see it.</summary>
/// <param name="Id">Entry id.</param>
/// <param name="Timestamp">When it happened (UTC).</param>
/// <param name="Actor">Who did it; <c>null</c> for the server itself.</param>
/// <param name="Action">What was done.</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="TargetType">Kind of object it was done to.</param>
/// <param name="TargetId">Id of that object.</param>
/// <param name="TargetUser">The account, when the target is one.</param>
/// <param name="Details">Short explanation.</param>
public sealed record AuditEntryDto(
    Guid Id,
    DateTimeOffset Timestamp,
    AuditUserDto? Actor,
    AuditAction Action,
    AuditOutcome Outcome,
    AuditTarget TargetType,
    Guid TargetId,
    AuditUserDto? TargetUser,
    string? Details);
