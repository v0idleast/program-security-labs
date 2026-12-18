using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Users;

/// <summary>
/// The second factor of an account: a secret shared with an authenticator app, and recovery codes.
/// </summary>
/// <remarks>
/// States: <c>Pending → Enabled</c>. It is enabled only after a code from the app was typed, so nobody locks themselves out with an app
/// that did not save the secret. The secret is kept encrypted; this class never sees it in clear.
/// </remarks>
public sealed class TwoFactorAuth
{
    private List<string> _recoveryCodeHashes = [];

    private TwoFactorAuth()
    {
        ProtectedSecret = string.Empty;
    }

    /// <summary>Account it belongs to (one row per account).</summary>
    public Guid UserId { get; private set; }

    /// <summary>Encrypted shared secret.</summary>
    public string ProtectedSecret { get; private set; }

    /// <summary>When the first code was confirmed; <c>null</c> while pending.</summary>
    public DateTimeOffset? EnabledAt { get; private set; }

    /// <summary>Step of the last accepted code. Codes of this and earlier steps are refused, so a code seen by somebody else is useless.</summary>
    public long LastStep { get; private set; }

    /// <summary>Hashes of the recovery codes that were not used yet.</summary>
    public IReadOnlyList<string> RecoveryCodeHashes => _recoveryCodeHashes;

    /// <summary>Grows with every change, so that one code cannot be accepted twice at the same moment.</summary>
    public int Version { get; private set; }

    /// <summary>Whether sign-in asks for a code.</summary>
    public bool IsEnabled => EnabledAt is not null;

    /// <summary>Begins the set-up.</summary>
    public static TwoFactorAuth Start(Guid userId, string protectedSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedSecret);
        return userId == Guid.Empty
            ? throw new ArgumentException("A second factor must belong to a user.", nameof(userId))
            : new TwoFactorAuth { UserId = userId, ProtectedSecret = protectedSecret };
    }

    /// <summary>Begins the set-up again with another secret.</summary>
    /// <exception cref="InvalidStateTransitionException">It is already enabled.</exception>
    public void Restart(string protectedSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedSecret);
        EnsurePending(nameof(Restart));
        ProtectedSecret = protectedSecret;
        Version++;
    }

    /// <summary>Finishes the set-up after a right code.</summary>
    /// <param name="step">Step of that code.</param>
    /// <param name="recoveryCodeHashes">Hashes of the recovery codes shown to the user.</param>
    /// <param name="now">Current time (UTC).</param>
    /// <exception cref="InvalidStateTransitionException">It is already enabled.</exception>
    public void Enable(long step, IEnumerable<string> recoveryCodeHashes, DateTimeOffset now)
    {
        EnsurePending(nameof(Enable));
        EnabledAt = now;
        LastStep = step;
        _recoveryCodeHashes = [.. recoveryCodeHashes];
        Version++;
    }

    /// <summary>Uses up the code of a step.</summary>
    /// <returns><c>false</c> when this or a later code was used before.</returns>
    public bool TryUseStep(long step)
    {
        if (!IsEnabled || step <= LastStep)
        {
            return false;
        }

        LastStep = step;
        Version++;
        return true;
    }

    /// <summary>Uses up a recovery code.</summary>
    /// <returns><c>false</c> when there is no such unused code.</returns>
    public bool TryUseRecoveryCode(string hash)
    {
        if (!IsEnabled || !_recoveryCodeHashes.Contains(hash))
        {
            return false;
        }

        _recoveryCodeHashes = [.. _recoveryCodeHashes.Where(h => h != hash)];
        Version++;
        return true;
    }

    /// <summary>Replaces all recovery codes; the old ones stop working.</summary>
    /// <exception cref="InvalidStateTransitionException">It is not enabled.</exception>
    public void ReplaceRecoveryCodes(IEnumerable<string> hashes)
    {
        if (!IsEnabled)
        {
            throw new InvalidStateTransitionException(nameof(TwoFactorAuth), "Pending", nameof(ReplaceRecoveryCodes));
        }

        _recoveryCodeHashes = [.. hashes];
        Version++;
    }

    /// <summary>Stores the same secret encrypted with another key.</summary>
    public void ReplaceEncryption(string protectedSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedSecret);
        ProtectedSecret = protectedSecret;
        Version++;
    }

    private void EnsurePending(string action)
    {
        if (IsEnabled)
        {
            throw new InvalidStateTransitionException(nameof(TwoFactorAuth), "Enabled", action);
        }
    }
}
