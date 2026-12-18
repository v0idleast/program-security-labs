using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using StudyForge.Api.Auth;
using StudyForge.Api.IntegrationTests.Auth;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;

namespace StudyForge.Api.IntegrationTests.Decks;

/// <summary>An HTTP client signed in as a freshly registered student, with typed helpers for deck and card calls.</summary>
internal sealed class StudentClient
{
    private StudentClient(HttpClient http, HttpResponseMessage signIn, AuthResponse auth)
    {
        Http = http;
        UserId = auth.User.Id;
        Email = auth.User.Email;
        AccessToken = auth.AccessToken;
        RefreshCookie = signIn.RefreshCookieValue();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
    }

    public HttpClient Http { get; }

    public Guid UserId { get; }

    public string Email { get; }

    public string AccessToken { get; }

    public string RefreshCookie { get; }

    public static Task<StudentClient> RegisterAsync(WebApplicationFactory<Program> factory, string displayName = "Test Student") =>
        CreateAsync(factory, http => http.RegisterAsync(AuthApi.UniqueEmail(), displayName: displayName));

    public static Task<StudentClient> SignInAsync(WebApplicationFactory<Program> factory, string email, string password = AuthApi.Password) =>
        CreateAsync(factory, http => http.LoginAsync(email, password));

    /// <summary>The administrator every test server has.</summary>
    public static Task<StudentClient> AdminAsync(WebApplicationFactory<Program> factory) =>
        SignInAsync(factory, StudyForgeApiFactory.AdminEmail, StudyForgeApiFactory.AdminPassword);

    private static async Task<StudentClient> CreateAsync(WebApplicationFactory<Program> factory, Func<HttpClient, Task<HttpResponseMessage>> signIn)
    {
        var http = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var response = await signIn(http);
        response.EnsureSuccessStatusCode();
        return new StudentClient(http, response, await response.ReadAuthAsync());
    }

    public Task<HttpResponseMessage> PostAsync(string url, object? body = null) =>
        Http.PostAsJsonAsync(url, body ?? new { }, ApiJson.Options);

    public Task<HttpResponseMessage> PutAsync(string url, object body) => Http.PutAsJsonAsync(url, body, ApiJson.Options);

    public async Task<DeckDto> CreateDeckAsync(string title = "Biology", string? subject = null, params string[] tags)
    {
        var response = await PostAsync("/api/decks", new SaveDeckRequest(title, subject, tags));
        response.EnsureSuccessStatusCode();
        return (await response.ReadAsync<DeckDto>())!;
    }

    public async Task<CardDto> CreateCardAsync(Guid deckId, CardContent content, string? explanation = null)
    {
        var response = await PostAsync("/api/cards", new CreateCardRequest(deckId, content, explanation));
        response.EnsureSuccessStatusCode();
        return (await response.ReadAsync<CardDto>())!;
    }

    public async Task<T?> GetAsync<T>(string url) => await Http.GetFromJsonAsync<T>(url, ApiJson.Options);
}

internal static class ResponseExtensions
{
    public static Task<T?> ReadAsync<T>(this HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<T>(ApiJson.Options);
}
