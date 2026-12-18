namespace StudyForge.Domain.Exceptions;

/// <summary>
/// Thrown when a value breaks an entity rule (empty title, malformed cloze text, too few options, …).
/// The API maps it to an HTTP 400 validation problem with the message under <see cref="Field"/>.
/// </summary>
public sealed class DomainValidationException : DomainException
{
    /// <summary>Creates the exception for one invalid field.</summary>
    /// <param name="field">camelCase name of the invalid field, e.g. <c>title</c>.</param>
    /// <param name="message">What is wrong, phrased for the user.</param>
    public DomainValidationException(string field, string message)
        : base(message)
    {
        Field = field;
    }

    /// <summary>camelCase name of the invalid field.</summary>
    public string Field { get; }
}
