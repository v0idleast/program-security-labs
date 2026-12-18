namespace StudyForge.Domain.Exceptions;

/// <summary>
/// Thrown when an allowed action does not fit the current state of the data (for example joining a group twice).
/// The API maps it to HTTP 409.
/// </summary>
public sealed class DomainConflictException : DomainException
{
    /// <summary>Creates the exception with a message that is safe to show to the user.</summary>
    public DomainConflictException(string message)
        : base(message)
    {
    }
}
