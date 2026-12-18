using System.Text.Json;
using System.Text.Json.Serialization;

namespace StudyForge.Api.IntegrationTests.Infrastructure;

/// <summary>JSON settings matching the API (web defaults, enums as names).</summary>
internal static class ApiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
