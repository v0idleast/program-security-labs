namespace StudyForge.Application.Generation;

/// <summary>An approved AI model.</summary>
/// <param name="Name">Model name.</param>
/// <param name="Label">Name shown to the student.</param>
/// <param name="Description">One-line description.</param>
/// <param name="IsDefault">Whether it is preselected.</param>
/// <param name="IsInstalled">Whether it can be used right now.</param>
/// <param name="SecondsPerCardFast">Typical seconds per card for English text.</param>
/// <param name="SecondsPerCardSlow">Typical seconds per card for Ukrainian text.</param>
/// <param name="SizeBytes">Size of the installed model, if known.</param>
/// <param name="Build">Its parameter count and quantisation, if known, e.g. "8.2B Q4_K_M".</param>
public sealed record AiModelInfo(
    string Name,
    string Label,
    string? Description,
    bool IsDefault,
    bool IsInstalled,
    double SecondsPerCardFast,
    double SecondsPerCardSlow,
    long? SizeBytes = null,
    string? Build = null);
