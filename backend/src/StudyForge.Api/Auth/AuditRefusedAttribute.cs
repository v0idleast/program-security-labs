using StudyForge.Domain.Auditing;

namespace StudyForge.Api.Auth;

/// <summary>
/// Marks an administrative change: when somebody without the role tries it, the attempt goes into the audit log
/// (see <see cref="AuditingAuthorizationResultHandler"/>). The route needs an <c>id</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AuditRefusedAttribute(AuditAction action) : Attribute
{
    /// <summary>The change that was tried.</summary>
    public AuditAction Action { get; } = action;
}
