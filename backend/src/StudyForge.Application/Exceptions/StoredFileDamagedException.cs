namespace StudyForge.Application.Exceptions;

/// <summary>A stored file is not the one that was saved: it was changed, exchanged, or cannot be decrypted.</summary>
public sealed class StoredFileDamagedException(string key, Exception innerException)
    : Exception($"The stored file '{key}' was changed or cannot be decrypted.", innerException);
