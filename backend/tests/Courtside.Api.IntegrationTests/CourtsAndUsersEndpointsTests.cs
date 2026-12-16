using System.Net;
using System.Net.Http.Json;

namespace Courtside.Api.IntegrationTests;

[Collection(nameof(ApiTestGroup))]
public sealed class CourtsAndUsersEndpointsTests(CourtsideApiFactory factory)
{
    private sealed record CourtBody(Guid Id, string Name, decimal HourlyRate, bool IsActive);

    private sealed record PagedUsers(List<TestHelpers.UserBody> Items, int TotalCount);

    [Fact]
    public async Task Courts_AreListedPublicly_FromSeed()
    {
        var courts = await factory.CreateClient().GetFromJsonAsync<List<CourtBody>>(new Uri("/api/v1/courts", UriKind.Relative));

        Assert.NotNull(courts);
        Assert.True(courts.Count >= 3);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Player", HttpStatusCode.Forbidden)]
    [InlineData("Coach", HttpStatusCode.Forbidden)]
    public async Task CreateCourt_NonAdmin_IsRejected(string? role, HttpStatusCode expected)
    {
        var client = role is null ? factory.CreateClient() : await factory.LoginAsAsync(role);

        var response = await client.PostAsJsonAsync("/api/v1/courts",
            new { name = "Hack", hourlyRate = 1m, isActive = true, sortOrder = 9 });

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Admin_CanCreateUpdateDeleteCourt_AndDuplicateNameIs409()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var name = $"מגרש בדיקה {Guid.NewGuid():N}"[..20];

        var created = await admin.PostAsJsonAsync("/api/v1/courts",
            new { name, hourlyRate = 150m, peakHourlyRate = 200m, isActive = true, sortOrder = 10 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var court = await created.Content.ReadFromJsonAsync<CourtBody>();

        var duplicate = await admin.PostAsJsonAsync("/api/v1/courts", new { name, hourlyRate = 150m, isActive = true, sortOrder = 11 });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var updated = await admin.PutAsJsonAsync($"/api/v1/courts/{court!.Id}",
            new { name, hourlyRate = 160m, isActive = false, sortOrder = 10 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var deleted = await admin.DeleteAsync(new Uri($"/api/v1/courts/{court.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task CreateCourt_InvalidRate_Returns400()
    {
        var admin = await factory.LoginAsAsync("Admin");

        var response = await admin.PostAsJsonAsync("/api/v1/courts",
            new { name = "Bad rate", hourlyRate = -5m, isActive = true, sortOrder = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task HallSettings_PublicRead_AdminOnlyWrite()
    {
        var settings = await factory.CreateClient().GetFromJsonAsync<Dictionary<string, object>>(new Uri("/api/v1/hall-settings", UriKind.Relative));
        Assert.Equal("Asia/Jerusalem", settings!["timeZoneId"].ToString());
        Assert.Equal("ראשון לציון", settings["address"].ToString());

        var coach = await factory.LoginAsAsync("Coach");
        var forbidden = await coach.PutAsJsonAsync("/api/v1/hall-settings", new { name = "x" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Users_AdminCanList_SearchEscapesWildcards()
    {
        var admin = await factory.LoginAsAsync("Admin");

        var all = await admin.GetFromJsonAsync<PagedUsers>(new Uri("/api/v1/users?search=courtside.demo", UriKind.Relative));
        Assert.True(all!.TotalCount >= 3);

        var wildcard = await admin.GetFromJsonAsync<PagedUsers>(new Uri("/api/v1/users?search=%25", UriKind.Relative));
        Assert.Equal(0, wildcard!.TotalCount);

        var player = await factory.LoginAsAsync("Player");
        var forbidden = await player.GetAsync(new Uri("/api/v1/users", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Admin_CannotChangeOwnRole()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var me = await admin.GetFromJsonAsync<TestHelpers.UserBody>(new Uri("/api/v1/auth/me", UriKind.Relative));

        var response = await admin.PatchAsJsonAsync($"/api/v1/users/{me!.Id}/role", new { role = "Player" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
