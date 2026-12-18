using StudyForge.Application.Auth;

namespace StudyForge.Api.Auth;

/// <summary>
/// Keeps the refresh token in an HTTP-only cookie that scripts cannot read (XSS cannot steal it),
/// limited to <c>/api/auth</c> and sent only to the same site (SameSite=Strict, against CSRF).
/// The short-lived access token travels in the response body and is held in memory by the SPA.
/// </summary>
public static class RefreshTokenCookie
{
    public const string Name = "sf_refresh";
    public const string Path = "/api/auth";

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    public static void Write(HttpResponse response, string token, DateTimeOffset expiresAt) =>
        response.Cookies.Append(Name, token, Options(response.HttpContext.Request, expiresAt));

    /// <summary>Puts the refresh token of a new session into the cookie and returns the rest as the response body.</summary>
    public static AuthResponse StartSession(HttpResponse response, AuthResult result)
    {
        Write(response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return new AuthResponse(result.User, result.AccessToken.Token, result.AccessToken.ExpiresAt);
    }

    public static void Delete(HttpResponse response) =>
        response.Cookies.Delete(Name, Options(response.HttpContext.Request, expiresAt: null));

    private static CookieOptions Options(HttpRequest request, DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expiresAt,
        IsEssential = true,
    };
}
