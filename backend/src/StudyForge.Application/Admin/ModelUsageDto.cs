namespace StudyForge.Application.Admin;

/// <summary>Use of one AI model.</summary>
/// <param name="Model">Model name.</param>
/// <param name="Jobs">Jobs that asked for it.</param>
/// <param name="AiCards">Cards it made.</param>
public sealed record ModelUsageDto(string Model, int Jobs, int AiCards);
