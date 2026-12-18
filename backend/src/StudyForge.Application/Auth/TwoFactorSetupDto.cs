namespace StudyForge.Application.Auth;

/// <summary>What an authenticator app needs. Shown once, during the set-up.</summary>
/// <param name="Secret">Shared secret for typing in.</param>
/// <param name="Uri">The same as an <c>otpauth://</c> address for a QR code.</param>
public sealed record TwoFactorSetupDto(string Secret, string Uri);
