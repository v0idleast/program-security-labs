namespace StudyForge.Infrastructure.Encryption;

/// <summary>Something could not be decrypted: it was changed, belongs elsewhere, or its key is missing. Nothing of it may be used.</summary>
public sealed class DecryptionException(string message, Exception? innerException = null) : Exception(message, innerException);
