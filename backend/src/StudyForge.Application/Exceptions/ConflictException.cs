namespace StudyForge.Application.Exceptions;

/// <summary>
/// Thrown when a request conflicts with existing data (for example a duplicate email).
/// The API maps it to HTTP 409.
/// </summary>
public class ConflictException : Exception
{
    /// <summary>Creates the exception with a message that is safe to show to the user.</summary>
    public ConflictException(string message)
        : base(message)
    {
    }
}
