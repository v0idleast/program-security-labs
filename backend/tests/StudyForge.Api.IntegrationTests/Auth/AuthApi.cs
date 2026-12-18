using System.Net.Http.Headers;
using System.Net.Http.Json;
using StudyForge.Api.Auth;
using StudyForge.Application.Auth;

namespace StudyForge.Api.IntegrationTests.Auth;

/// <summary>Small helpers for calling the auth endpoints with explicit cookie handling.</summary>
internal static class AuthApi
{
    public const string Password = "correct-horse-7";

    public static string UniqueEmail() => $"student-{Guid.NewGuid():N}@uni.test";

    public static Task<HttpResponseMessage> RegisterAsync(this HttpClient client, string email, string password = Password, string displayName = "Test Student") =>
        client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, password, displayName));

    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password = Password) =>
        client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));

    public static Task<HttpResponseMessage> RefreshAsync(this HttpClient client, string? refreshCookie) =>
        client.SendAsync(WithCookie(new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh"), refreshCookie));

    public static Task<HttpResponseMessage> LogoutAsync(this HttpClient client, string? refreshCookie) =>
        client.SendAsync(WithCookie(new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout"), refreshCookie));

    public static Task<HttpResponseMessage> MeAsync(this HttpClient client, string? accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return client.SendAsync(request);
    }

    public static async Task<AuthResponse> ReadAuthAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<AuthResponse>())!;

    /// <summary>The raw <c>Set-Cookie</c> header for the refresh-token cookie.</summary>
    public static string RefreshSetCookie(this HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(RefreshTokenCookie.Name + "=", StringComparison.Ordinal));

    /// <summary>The refresh-token value from the response's <c>Set-Cookie</c> header.</summary>
    public static string RefreshCookieValue(this HttpResponseMessage response)
    {
        var header = response.RefreshSetCookie();
        return header[(RefreshTokenCookie.Name.Length + 1)..header.IndexOf(';')];
    }

    private static HttpRequestMessage WithCookie(HttpRequestMessage request, string? refreshCookie)
    {
        if (refreshCookie is not null)
        {
            request.Headers.Add("Cookie", $"{RefreshTokenCookie.Name}={refreshCookie}");
        }

        return request;
    }
}
