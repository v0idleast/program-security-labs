namespace StudyForge.Application.Auth;

/// <summary>Creates signed access tokens (JWT) for authenticated users.</summary>
public interface IAccessTokenIssuer
{
    /// <summary>Issues an access token carrying the user's id, email, name and role.</summary>
    AccessToken Issue(UserAccount account);
}
