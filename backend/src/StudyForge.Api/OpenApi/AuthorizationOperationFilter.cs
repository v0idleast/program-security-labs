using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace StudyForge.Api.OpenApi;

/// <summary>
/// Describes in the OpenAPI document who may call an operation: the bearer requirement only where sign-in is needed,
/// the required role, and the 401, 403 and 429 answers that the authentication, role and rate-limit layers give.
/// </summary>
public sealed class AuthorizationOperationFilter : IOperationFilter
{
    /// <summary>Name of the bearer security scheme in the document.</summary>
    public const string SchemeName = "Bearer";

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        var anonymous = metadata.OfType<IAllowAnonymous>().Any();
        var roles = metadata.OfType<IAuthorizeData>()
            .SelectMany(a => (a.Roles ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct()
            .ToList();
        var rateLimited = metadata.OfType<EnableRateLimitingAttribute>().Any();

        operation.Responses ??= [];
        var notes = new List<string>();

        if (anonymous)
        {
            notes.Add("**Sign-in:** not required.");
        }
        else
        {
            operation.Security =
            [
                new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(SchemeName, context.Document)] = [] },
            ];
            notes.Add(roles.Count == 0
                ? "**Sign-in:** required (any active account)."
                : $"**Sign-in:** required, role **{string.Join(" or ", roles)}**.");
            Describe(operation, context.Document, "401", "Missing, expired or revoked access token, or the account was blocked.");
            if (roles.Count > 0)
            {
                Describe(operation, context.Document, "403", $"The caller is not in role {string.Join(" or ", roles)}.");
            }
        }

        if (rateLimited)
        {
            notes.Add("**Rate limit:** a fixed number of requests per minute (see `RateLimiting:*` settings).");
            Describe(operation, context.Document, "429", "Too many requests in the last minute; try again later.");
        }

        var note = string.Join(" ", notes);
        operation.Description = string.IsNullOrWhiteSpace(operation.Description) ? note : $"{operation.Description}\n\n{note}";
    }

    /// <summary>Adds a ProblemDetails response for <paramref name="code"/>, or gives an existing one a clearer text.</summary>
    private static void Describe(OpenApiOperation operation, OpenApiDocument document, string code, string description)
    {
        if (operation.Responses!.TryGetValue(code, out var existing) && existing is OpenApiResponse response)
        {
            if (string.IsNullOrWhiteSpace(response.Description) || response.Description is "Unauthorized" or "Forbidden" or "Too Many Requests")
            {
                response.Description = description;
            }

            return;
        }

        operation.Responses[code] = new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                ["application/problem+json"] = new() { Schema = new OpenApiSchemaReference("ProblemDetails", document) },
            },
        };
    }
}
