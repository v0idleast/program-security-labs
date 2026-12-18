namespace StudyForge.Application.Exceptions;

/// <summary>
/// Thrown when input is well-formed but breaks a validation rule that is only known deeper in the
/// stack (for example the password policy). The API maps it to an HTTP 400 validation problem
/// with the same shape as model-binding errors.
/// </summary>
public sealed class RequestValidationException : Exception
{
    /// <summary>Creates the exception from field errors (field name → messages).</summary>
    public RequestValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.")
    {
        Errors = errors;
    }

    /// <summary>Validation messages per field (camelCase field names).</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
