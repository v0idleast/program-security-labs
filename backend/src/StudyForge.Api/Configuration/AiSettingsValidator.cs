using Microsoft.Extensions.Options;
using StudyForge.Application.Generation;

namespace StudyForge.Api.Configuration;

/// <summary>Stops the application at start when the <c>Ai</c> settings are unsafe or out of range.</summary>
public sealed class AiSettingsValidator : IValidateOptions<AiSettings>
{
    public ValidateOptionsResult Validate(string? name, AiSettings options) =>
        options.Validate() is { } error ? ValidateOptionsResult.Fail(error) : ValidateOptionsResult.Success;
}
