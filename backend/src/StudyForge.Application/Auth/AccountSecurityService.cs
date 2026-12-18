using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Users;

namespace StudyForge.Application.Auth;

/// <summary>
/// The signed-in user's own credentials: password, second factor and recovery codes. Every change asks for the password again, ends all other
/// sessions and is written to the audit log in the same transaction.
/// </summary>
/// <remarks>Wrong answers are validation errors (400), not 401: the session itself is fine.</remarks>
public sealed class AccountSecurityService(
    IUserAccountStore accounts,
    ITwoFactorRepository twoFactors,
    IRefreshTokenRepository changes,
    ISecretProtector protector,
    SecondFactorVerifier verifier,
    SessionIssuer sessions,
    AuditTrail audit,
    ICurrentUser currentUser,
    IClock clock)
{
    /// <summary>Name shown in the authenticator app.</summary>
    public const string Issuer = "StudyForge";

    private const string WrongPassword = "This is not your present password.";
    private const string WrongCode = "The code is wrong or was already used.";
    private const string Locked = "Too many failed attempts. Try again in a few minutes.";

    /// <summary>Tells whether the second factor is on and how many recovery codes are left.</summary>
    public async Task<TwoFactorStatusDto> GetStatusAsync(CancellationToken cancellationToken)
    {
        var account = await AccountAsync(cancellationToken);
        var enabled = await twoFactors.FindAsync(account.Id, cancellationToken) is { IsEnabled: true } t ? t : null;
        return new TwoFactorStatusDto(enabled is not null, enabled?.EnabledAt, enabled?.RecoveryCodeHashes.Count ?? 0, sessions.NeedsSecondFactor(account));
    }

    /// <summary>Makes a secret for the authenticator app. Nothing changes for sign-in until <see cref="EnableAsync"/>.</summary>
    /// <exception cref="InvalidStateTransitionException">It is already on.</exception>
    public async Task<TwoFactorSetupDto> BeginSetupAsync(ConfirmPasswordRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = await AccountAsync(cancellationToken);
        await ConfirmPasswordAsync(request.Password, "password", AuditAction.EnableTwoFactor, cancellationToken);

        var secret = Totp.GenerateSecret();
        if (await twoFactors.FindAsync(account.Id, cancellationToken) is { } existing)
        {
            existing.Restart(protector.Protect(secret, account.Id));
        }
        else
        {
            twoFactors.Add(TwoFactorAuth.Start(account.Id, protector.Protect(secret, account.Id)));
        }

        await changes.SaveChangesAsync(cancellationToken);
        var text = Totp.ToBase32(secret);
        return new TwoFactorSetupDto(
            text, $"otpauth://totp/{Issuer}:{Uri.EscapeDataString(account.Email)}?secret={text}&issuer={Issuer}&algorithm=SHA1&digits={Totp.Digits}&period={Totp.StepSeconds}");
    }

    /// <summary>Turns the second factor on after the first right code.</summary>
    /// <exception cref="RequestValidationException">The code is wrong.</exception>
    public async Task<TwoFactorEnabled> EnableAsync(EnableTwoFactorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var twoFactor = await twoFactors.FindAsync(currentUser.UserId, cancellationToken)
            ?? throw new DomainConflictException("Start the set-up first.");
        if (protector.Unprotect(twoFactor.ProtectedSecret, twoFactor.UserId) is not { } secret
            || Totp.FindStep(secret, RecoveryCode.Normalize(request.Code), clock.UtcNow) is not { } step)
        {
            throw Invalid("code", "The code is wrong. Check that the time of your phone is set automatically.");
        }

        var codes = RecoveryCode.GenerateSet();
        twoFactor.Enable(step, codes.Select(RecoveryCode.Hash), clock.UtcNow);
        return new TwoFactorEnabled(await RestartSessionsAsync(AuditAction.EnableTwoFactor, hasSecondFactor: true, cancellationToken), codes);
    }

    /// <summary>Turns the second factor off.</summary>
    /// <exception cref="DomainConflictException">This account needs it, or it is not on.</exception>
    public async Task<AuthResult> DisableAsync(ConfirmTwoFactorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (sessions.NeedsSecondFactor(await AccountAsync(cancellationToken)))
        {
            throw new DomainConflictException("Administrators cannot turn two-factor sign-in off.");
        }

        var twoFactor = await EnabledAsync(cancellationToken);
        await ConfirmBothAsync(request, AuditAction.DisableTwoFactor, cancellationToken);
        twoFactors.Remove(twoFactor);
        return await RestartSessionsAsync(AuditAction.DisableTwoFactor, hasSecondFactor: false, cancellationToken);
    }

    /// <summary>Makes new recovery codes; the old ones stop working.</summary>
    /// <exception cref="DomainConflictException">The second factor is not on.</exception>
    public async Task<IReadOnlyList<string>> RenewRecoveryCodesAsync(ConfirmTwoFactorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var twoFactor = await EnabledAsync(cancellationToken);
        await ConfirmBothAsync(request, AuditAction.RenewRecoveryCodes, cancellationToken);
        var codes = RecoveryCode.GenerateSet();
        twoFactor.ReplaceRecoveryCodes(codes.Select(RecoveryCode.Hash));
        audit.Record(currentUser.UserId, AuditAction.RenewRecoveryCodes, AuditTarget.User, currentUser.UserId);
        await changes.SaveChangesAsync(cancellationToken);
        return codes;
    }

    /// <summary>Changes the password.</summary>
    /// <exception cref="RequestValidationException">The present password is wrong or the new one is not allowed.</exception>
    public async Task<AuthResult> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await ConfirmPasswordAsync(request.CurrentPassword, "currentPassword", AuditAction.ChangePassword, cancellationToken);
        if (request.NewPassword == request.CurrentPassword)
        {
            throw Invalid("newPassword", "Choose a password that differs from the present one.");
        }

        await accounts.SetPasswordAsync(currentUser.UserId, request.NewPassword, cancellationToken);
        var hasSecondFactor = await twoFactors.FindAsync(currentUser.UserId, cancellationToken) is { IsEnabled: true };
        return await RestartSessionsAsync(AuditAction.ChangePassword, hasSecondFactor, cancellationToken);
    }

    private async Task<AuthResult> RestartSessionsAsync(AuditAction action, bool hasSecondFactor, CancellationToken cancellationToken)
    {
        var account = await accounts.RenewSessionStampAsync(currentUser.UserId, cancellationToken);
        var result = await sessions.ReplaceAllAsync(account with { HasSecondFactor = hasSecondFactor }, cancellationToken);
        audit.Record(account.Id, action, AuditTarget.User, account.Id);
        await changes.SaveChangesAsync(cancellationToken);
        return result;
    }

    private async Task ConfirmBothAsync(ConfirmTwoFactorRequest request, AuditAction action, CancellationToken cancellationToken)
    {
        await ConfirmPasswordAsync(request.Password, "password", action, cancellationToken);
        var check = await verifier.VerifyAsync(currentUser.UserId, request.Code, cancellationToken);
        if (check is CodeCheck.Wrong or CodeCheck.LockedOut)
        {
            await audit.RecordDeniedAsync(currentUser.UserId, action, AuditTarget.User, currentUser.UserId, "Wrong code.", cancellationToken);
            throw Invalid("code", check == CodeCheck.Wrong ? WrongCode : Locked);
        }
    }

    private async Task ConfirmPasswordAsync(string password, string field, AuditAction action, CancellationToken cancellationToken)
    {
        var check = await accounts.CheckPasswordAsync(currentUser.UserId, password, cancellationToken);
        if (check != CredentialCheckStatus.Succeeded)
        {
            await audit.RecordDeniedAsync(currentUser.UserId, action, AuditTarget.User, currentUser.UserId, "Wrong password.", cancellationToken);
            throw Invalid(field, check == CredentialCheckStatus.LockedOut ? Locked : WrongPassword);
        }
    }

    private async Task<TwoFactorAuth> EnabledAsync(CancellationToken cancellationToken) =>
        await twoFactors.FindAsync(currentUser.UserId, cancellationToken) is { IsEnabled: true } twoFactor
            ? twoFactor
            : throw new DomainConflictException("Two-factor sign-in is not turned on.");

    private async Task<UserAccount> AccountAsync(CancellationToken cancellationToken) =>
        await accounts.FindByIdAsync(currentUser.UserId, cancellationToken) ?? throw new EntityNotFoundException("User", currentUser.UserId);

    private static RequestValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
