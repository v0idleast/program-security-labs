namespace StudyForge.Application.Auth;

/// <summary>Encrypts small secrets before they are stored. The key is kept outside the database.</summary>
public interface ISecretProtector
{
    /// <summary>Encrypts and signs a secret.</summary>
    /// <param name="secret">The secret.</param>
    /// <param name="userId">Account it belongs to; it can be decrypted only for the same one.</param>
    string Protect(byte[] secret, Guid userId);

    /// <summary>Decrypts a secret; <c>null</c> when it was changed or its key is missing.</summary>
    byte[]? Unprotect(string protectedSecret, Guid userId);
}
