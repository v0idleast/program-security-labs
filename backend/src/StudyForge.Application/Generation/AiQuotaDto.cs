namespace StudyForge.Application.Generation;

/// <summary>Daily AI limit of the student.</summary>
/// <param name="Limit">AI cards per UTC day.</param>
/// <param name="Used">AI cards generated today.</param>
/// <param name="Remaining">AI cards left today.</param>
public sealed record AiQuotaDto(int Limit, int Used, int Remaining);
