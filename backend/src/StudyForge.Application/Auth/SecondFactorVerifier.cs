using StudyForge.Application.Abstractions;
using StudyForge.Domain.Users;

namespace StudyForge.Application.Auth;

/// <summary>
/// Checks codes of the second factor. Wrong codes count towards the same lock as wrong passwords, so six digits cannot be tried out.
/// </summary>
public sealed class SecondFactorVerifier(ITwoFactorRepository twoFactors, IUserAccountStore accounts, ISecretProtector protector, IClock clock)
{
    /// <summary>Checks a code and uses it up. The caller saves that together with what the code was needed for.</summary>
    public async Task<CodeCheck> VerifyAsync(Guid userId, string code, CancellationToken cancellationToken)
    {
        if (await accounts.IsLockedOutAsync(userId, cancellationToken))
        {
            return CodeCheck.LockedOut;
        }

        var result = await twoFactors.FindAsync(userId, cancellationToken) is { } twoFactor ? Use(twoFactor, RecoveryCode.Normalize(code)) : CodeCheck.Wrong;
        if (result == CodeCheck.Wrong)
        {
            return await accounts.CountFailureAsync(userId, cancellationToken) ? CodeCheck.LockedOut : CodeCheck.Wrong;
        }

        await accounts.ResetFailuresAsync(userId, cancellationToken);
        return result;
    }

    private CodeCheck Use(TwoFactorAuth twoFactor, string code)
    {
        if (code.Length != Totp.Digits)
        {
            return twoFactor.TryUseRecoveryCode(RecoveryCode.Hash(code)) ? CodeCheck.RecoveryCode : CodeCheck.Wrong;
        }

        // Without the key (a database moved to another computer) only recovery codes work.
        return protector.Unprotect(twoFactor.ProtectedSecret, twoFactor.UserId) is { } secret
            && Totp.FindStep(secret, code, clock.UtcNow) is { } step
            && twoFactor.TryUseStep(step)
                ? CodeCheck.OneTimeCode
                : CodeCheck.Wrong;
    }
}
