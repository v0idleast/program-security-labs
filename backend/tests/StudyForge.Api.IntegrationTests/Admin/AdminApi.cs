using System.Net;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Admin;
using StudyForge.Application.Auditing;

namespace StudyForge.Api.IntegrationTests.Admin;

/// <summary>Calls of the administration endpoints.</summary>
internal static class AdminApi
{
    public static Task<HttpResponseMessage> BlockAsync(this StudentClient admin, Guid userId) => admin.PostAsync($"/api/admin/users/{userId}/block");

    public static Task<HttpResponseMessage> UnblockAsync(this StudentClient admin, Guid userId) => admin.PostAsync($"/api/admin/users/{userId}/unblock");

    public static Task<HttpResponseMessage> SetQuotaAsync(this StudentClient admin, Guid userId, object? quota) =>
        admin.PutAsync($"/api/admin/users/{userId}/quota", new { dailyAiQuota = quota });

    public static async Task<PagedResult<AdminUserDto>> UsersAsync(this StudentClient admin, string query = "") =>
        (await admin.GetAsync<PagedResult<AdminUserDto>>($"/api/admin/users?{query}"))!;

    public static async Task<AdminUserDto> UserAsync(this StudentClient admin, Guid userId) =>
        (await admin.GetAsync<AdminUserDto>($"/api/admin/users/{userId}"))!;

    public static async Task<PagedResult<AuditEntryDto>> AuditAsync(this StudentClient admin, string query = "") =>
        (await admin.GetAsync<PagedResult<AuditEntryDto>>($"/api/admin/audit?{query}"))!;

    public static async Task<HttpResponseMessage> OkAsync(this Task<HttpResponseMessage> call)
    {
        var response = await call;
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return response;
    }
}
