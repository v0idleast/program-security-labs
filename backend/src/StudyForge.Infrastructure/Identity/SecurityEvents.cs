using Microsoft.Extensions.Logging;
using StudyForge.Application.Auth;

namespace StudyForge.Infrastructure.Identity;

/// <summary><see cref="ISecurityEvents"/> written to the server log.</summary>
internal sealed class SecurityEvents(ILogger<SecurityEvents> logger) : ISecurityEvents
{
    private static readonly EventId UnknownEmail = new(2001, "auth.unknown_email");
    private static readonly EventId Reuse = new(2002, "auth.token_reuse");

    public void SignInWithUnknownEmail() => logger.LogWarning(UnknownEmail, "Sign-in with an unknown email");

    public void RefreshTokenReused(Guid userId) =>
        logger.LogWarning(Reuse, "An exchanged refresh token of account {AccountId} was used again; all its sessions were ended", userId);
}
