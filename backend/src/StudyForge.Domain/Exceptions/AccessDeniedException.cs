namespace StudyForge.Domain.Exceptions;

/// <summary>
/// Thrown when the current user is identified but not allowed to perform the action
/// (for example a blocked account trying to sign in). The API maps it to HTTP 403.
/// </summary>
public sealed class AccessDeniedException : DomainException
{
    /// <summary>Creates the exception with a message that is safe to show to the user.</summary>
    public AccessDeniedException(string message)
        : base(message)
    {
    }
}
