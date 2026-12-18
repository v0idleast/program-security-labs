using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace StudyForge.Api.OpenApi;

/// <summary>
/// Replaces the bare reason phrases ("Bad Request", "Not Found", …) of error responses that have no description of
/// their own with what the code means in StudyForge. All of them are RFC 7807 problem documents.
/// </summary>
public sealed class ProblemResponsesOperationFilter : IOperationFilter
{
    private static readonly Dictionary<string, (string Phrase, string Meaning)> Meanings = new()
    {
        ["400"] = ("Bad Request", "Invalid input: a validation problem with `errors` keyed by field."),
        ["404"] = ("Not Found", "Not found, or it belongs to another user."),
        ["409"] = ("Conflict", "Not allowed in the current state, or changed at the same moment by another request."),
        ["413"] = ("Payload Too Large", "The file is larger than the limit."),
    };

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (operation.Responses is null)
        {
            return;
        }

        foreach (var (code, response) in operation.Responses)
        {
            if (response is OpenApiResponse concrete
                && Meanings.TryGetValue(code, out var meaning)
                && (string.IsNullOrWhiteSpace(concrete.Description) || concrete.Description == meaning.Phrase))
            {
                concrete.Description = meaning.Meaning;
            }
        }
    }
}
