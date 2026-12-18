namespace StudyForge.Api.Health;

/// <summary>Body of <c>GET /api/health</c>.</summary>
/// <param name="Status">Overall status: Healthy, Degraded or Unhealthy.</param>
/// <param name="Version">Backend build version.</param>
/// <param name="Checks">Status of each individual check (e.g. <c>database</c>).</param>
public sealed record HealthResponse(string Status, string Version, IReadOnlyDictionary<string, string> Checks);
