namespace StudyForge.Application.Exceptions;

/// <summary>
/// Thrown when credentials or a refresh token are missing, wrong, expired or revoked.
/// The API maps it to HTTP 401. Messages are deliberately generic so they do not reveal
/// whether an account exists.
/// </summary>
public sealed class AuthenticationFailedException : Exception
{
    /// <summary>Message used for every wrong email/password combination.</summary>
    public const string InvalidCredentialsMessage = "Invalid email or password.";

    /// <summary>Creates the exception with a message that is safe to show to the user.</summary>
    public AuthenticationFailedException(string message = InvalidCredentialsMessage)
        : base(message)
    {
    }
}
