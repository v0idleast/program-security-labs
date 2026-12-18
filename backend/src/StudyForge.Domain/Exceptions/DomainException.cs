namespace StudyForge.Domain.Exceptions;

/// <summary>
/// Base type for violations of a domain rule. The API maps it to an RFC 7807 problem response.
/// </summary>
public abstract class DomainException : Exception
{
    /// <summary>Creates a domain exception with a human-readable message.</summary>
    protected DomainException(string message)
        : base(message)
    {
    }
}
