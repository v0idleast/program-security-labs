namespace StudyForge.Application.Exceptions;

/// <summary>
/// Thrown when another request changed the same data at the same moment and nothing was saved. Loading the data and trying
/// again usually helps; otherwise the API answers HTTP 409.
/// </summary>
public sealed class ConcurrentChangeException : ConflictException
{
    /// <summary>Creates the exception with a message that is safe to show to the user.</summary>
    public ConcurrentChangeException(string message)
        : base(message)
    {
    }
}
