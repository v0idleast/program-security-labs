using System.Net;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Application.Decks;
using StudyForge.Application.Groups;

namespace StudyForge.Api.IntegrationTests.Groups;

/// <summary>Helpers for the group endpoints.</summary>
internal static class GroupApi
{
    public static async Task<GroupDto> CreateGroupAsync(this StudentClient owner, string name = "Study group", params StudentClient[] members)
    {
        var response = await owner.PostAsync("/api/groups", new SaveGroupRequest(name));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var group = (await response.ReadAsync<GroupDto>())!;
        foreach (var member in members)
        {
            (await member.JoinAsync(group.JoinCode!)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        return group;
    }

    public static Task<HttpResponseMessage> JoinAsync(this StudentClient student, string code) =>
        student.PostAsync("/api/groups/join", new JoinGroupRequest(code));

    public static Task<HttpResponseMessage> ShareAsync(this StudentClient student, Guid groupId, Guid deckId) =>
        student.PostAsync($"/api/groups/{groupId}/decks", new ShareDeckRequest(deckId));

    public static async Task<GroupDto> GroupAsync(this StudentClient student, Guid groupId) =>
        (await student.GetAsync<GroupDto>($"/api/groups/{groupId}"))!;

    public static Task<HttpResponseMessage> CopyAsync(this StudentClient student, Guid deckId) => student.PostAsync($"/api/decks/{deckId}/copy");

    public static async Task<DeckDto> CopyOkAsync(this StudentClient student, Guid deckId)
    {
        var response = await student.CopyAsync(deckId);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        response.Headers.Location.Should().NotBeNull();
        return (await response.ReadAsync<DeckDto>())!;
    }

    public static async Task<HttpStatusCode> StatusAsync(this Task<HttpResponseMessage> response) => (await response).StatusCode;
}
