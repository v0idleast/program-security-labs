namespace StudyForge.Application.Auth;

/// <summary>Encrypts small secrets before they are stored. The key is kept outside the database.</summary>
public interface ISecretProtector
{
    /// <summary>Encrypts and signs a secret.</summary>
    string Protect(byte[] secret);

    /// <summary>Decrypts a secret; <c>null</c> when it was changed or its key is missing.</summary>
    byte[]? Unprotect(string protectedSecret);
}
