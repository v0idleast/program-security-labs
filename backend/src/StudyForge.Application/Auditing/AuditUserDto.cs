namespace StudyForge.Application.Auditing;

/// <summary>Account named in an audit entry.</summary>
/// <param name="Id">Account id.</param>
/// <param name="DisplayName">Name; <c>null</c> when the account no longer exists.</param>
/// <param name="Email">Email; <c>null</c> when the account no longer exists.</param>
public sealed record AuditUserDto(Guid Id, string? DisplayName, string? Email);
