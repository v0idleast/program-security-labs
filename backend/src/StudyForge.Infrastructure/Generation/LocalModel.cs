namespace StudyForge.Infrastructure.Generation;

/// <summary>A model installed in Ollama on this computer.</summary>
/// <param name="Name">Model name.</param>
/// <param name="SizeBytes">Size on disk.</param>
/// <param name="Build">Parameter count and quantisation, e.g. "8.2B Q4_K_M".</param>
public sealed record LocalModel(string Name, long? SizeBytes, string? Build);
