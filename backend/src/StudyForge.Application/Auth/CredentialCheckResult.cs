namespace StudyForge.Application.Auth;

/// <summary>Result of <see cref="IUserAccountStore.CheckCredentialsAsync"/>.</summary>
/// <param name="Status">Outcome of the check.</param>
/// <param name="Account">
/// The account with this email, <c>null</c> when there is none. Signed in only when <paramref name="Status"/> is
/// <see cref="CredentialCheckStatus.Succeeded"/>; otherwise it only serves the audit log.
/// </param>
public sealed record CredentialCheckResult(CredentialCheckStatus Status, UserAccount? Account);
