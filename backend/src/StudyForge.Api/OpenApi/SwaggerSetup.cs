using Microsoft.OpenApi;

namespace StudyForge.Api.OpenApi;

/// <summary>Builds the OpenAPI document shown by Swagger UI in the Development environment.</summary>
public static class SwaggerSetup
{
    private const string Description = """
        REST API of StudyForge: decks and flashcards, study materials, card generation by a local AI model or by rules,
        spaced-repetition reviews, quizzes, statistics, study groups, import/export and administration.

        **Authentication.** Call `POST /api/auth/login` (or `/register`). The answer contains a short-lived access token;
        send it as `Authorization: Bearer <token>`. The refresh token is an HTTP-only cookie limited to `/api/auth`;
        `POST /api/auth/refresh` exchanges it for a new pair. Every endpoint needs a signed-in, unblocked account unless its
        description says otherwise; administration needs the role `Admin`.

        **Errors.** Every error is an RFC 7807 problem document (`application/problem+json`) with `status`, `title` and
        usually `detail`. Validation errors (400) add `errors`, keyed by the field name:

            { "status": 400, "title": "One or more validation errors occurred.",
              "errors": { "Title": ["The Title field is required."] } }

        **Ownership.** A deck, card, material, job, quiz or group of somebody else answers **404**, as if it did not exist.
        **409** means the request is valid but not allowed in the current state (archived deck, card already accepted,
        quiz already submitted, a job already running, a change made at the same moment by another request).

        **Days and time zones.** Times are UTC (ISO 8601). Endpoints with a `timeZone` parameter take an IANA name such as
        `Europe/Kyiv` (default UTC) and count days in it; the web app sends the browser's zone.

        **Paging.** Administration lists take `page` (from 1) and `pageSize` (1–100, default 20) and return
        `{ items, total, page, pageSize }`.

        **Limits.** Uploads: 10 MB per file and 500 MB per student by default. Imports: 5 MB and 2000 cards per file.
        Pasted text: 20–200 000 characters.
        """;

    /// <summary>Registers Swagger generation with descriptions from the XML comments of all StudyForge assemblies.</summary>
    public static IServiceCollection AddStudyForgeSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "StudyForge API",
                Version = "v1",
                Description = Description,
            });

            // Controllers describe operations and tags; Application and Domain describe request, response and enum types.
            foreach (var assembly in new[] { "StudyForge.Api", "StudyForge.Application", "StudyForge.Domain" })
            {
                var path = Path.Combine(AppContext.BaseDirectory, $"{assembly}.xml");
                if (File.Exists(path))
                {
                    options.IncludeXmlComments(path, includeControllerXmlComments: assembly == "StudyForge.Api");
                }
            }

            options.AddSecurityDefinition(AuthorizationOperationFilter.SchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Access token from /api/auth/login, /register or /refresh (valid for 15 minutes by default).",
            });
            options.OperationFilter<AuthorizationOperationFilter>();
            options.OperationFilter<ProblemResponsesOperationFilter>();
            options.SupportNonNullableReferenceTypes();
        });
        return services;
    }
}
