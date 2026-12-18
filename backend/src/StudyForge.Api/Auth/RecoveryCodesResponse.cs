namespace StudyForge.Api.Auth;

/// <summary>New recovery codes, shown only now.</summary>
/// <param name="RecoveryCodes">Ten codes, each works once.</param>
public sealed record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes);
