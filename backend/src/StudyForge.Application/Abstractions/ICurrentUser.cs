namespace StudyForge.Application.Abstractions;

/// <summary>
/// The authenticated user of the current request. Services use it to scope every query to the
/// caller's own data (per-user data isolation).
/// </summary>
public interface ICurrentUser
{
    /// <summary>Whether the request carries a valid access token.</summary>
    bool IsAuthenticated { get; }

    /// <summary>Id of the authenticated user.</summary>
    /// <exception cref="Exceptions.AuthenticationFailedException">The request is anonymous.</exception>
    Guid UserId { get; }
}
