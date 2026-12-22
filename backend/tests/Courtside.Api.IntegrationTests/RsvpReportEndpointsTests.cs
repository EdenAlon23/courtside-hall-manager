using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Courtside.Api.IntegrationTests;

[Collection(nameof(ApiTestGroup))]
public sealed class RsvpReportEndpointsTests(CourtsideApiFactory factory)
{
    private sealed record TeamBody(Guid Id, string Name);

    private sealed record RosterBody(Guid PlayerId, string FullName);

    private sealed record PlayerRowBody(
        Guid PlayerId, string FullName, short? JerseyNumber, bool HasAppAccount,
        int EventCount, int Going, int NotGoing, int Maybe, int NoAnswer, double? GoingRate, double? AnswerRate);

    private sealed record ReportBody(Guid TeamId, DateOnly From, DateOnly To, int EventCount, List<PlayerRowBody> Players);

    private static readonly TimeZoneInfo HallTz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");

    private static DateOnly HallToday() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, HallTz).DateTime);

    private static DateTimeOffset HallLocalToUtc(DateOnly date, TimeOnly time) =>
        new(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(date.ToDateTime(time), DateTimeKind.Unspecified), HallTz));

    private static async Task<TeamBody> CreateTeamAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/v1/teams", new { name = $"נוכחות {Guid.NewGuid():N}"[..20], color = "#22C55E", isActive = true });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TeamBody>())!;
    }

    private static async Task<RosterBody> AddPlayerAsync(HttpClient client, Guid teamId, string name, short? jersey = null)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/teams/{teamId}/players",
            new { fullName = name, phone = $"050{Random.Shared.Next(1000000, 9999999)}", jerseyNumber = jersey, role = "Player", privacyNoticeGiven = true });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RosterBody>())!;
    }

    /// <summary>Creates an event through the API (which requires a future start) then backdates/cancels it directly, as needed.</summary>
    private async Task<Guid> CreateEventAsync(HttpClient coach, Guid teamId, DateTimeOffset startUtc, bool cancelled = false)
    {
        var placeholderStart = DateTimeOffset.UtcNow.AddDays(1).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
        var created = await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events",
            new { type = "Practice", title = $"אימון {Guid.NewGuid():N}", startLocal = placeholderStart, durationMinutes = 60 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<Dictionary<string, object>>())!["id"].ToString()!;
        var eventId = Guid.Parse(id);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var row = await db.TeamEvents.SingleAsync(e => e.Id == eventId);
        row.StartUtc = startUtc;
        row.EndUtc = startUtc.AddMinutes(60);
        row.IsCancelled = cancelled;
        await db.SaveChangesAsync();
        return eventId;
    }

    private async Task SetJoinedAtAsync(Guid teamId, Guid playerId, DateTimeOffset joinedAt)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var member = await db.TeamMembers.SingleAsync(m => m.TeamId == teamId && m.PlayerId == playerId);
        member.JoinedAt = joinedAt;
        await db.SaveChangesAsync();
    }

    private async Task AddRsvpAsync(Guid eventId, Guid playerId, RsvpStatus status)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        db.EventRsvps.Add(new EventRsvp { EventId = eventId, PlayerId = playerId, Status = status, RespondedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
    }

    /// <summary>Links the player to a freshly inserted, otherwise-unused user row, to simulate an app account.</summary>
    private async Task GivePlayerAppAccountAsync(Guid playerId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var now = DateTimeOffset.UtcNow;
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            FullName = "Linked Player",
            Email = $"linked-{Guid.NewGuid():N}@courtside.test",
            PasswordHash = "not-a-real-hash",
            Role = UserRole.Player,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Users.Add(user);
        var player = await db.Players.SingleAsync(p => p.Id == playerId);
        player.UserId = user.Id;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Coach_SeesRatesPerPlayer_OrderedByGoingRate_ExcludingCancelledAndNotYetStarted()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var today = HallToday();

        var p1 = await AddPlayerAsync(coach, team.Id, "שחקן ראשון");
        var p2 = await AddPlayerAsync(coach, team.Id, "שחקן שני");
        var p3 = await AddPlayerAsync(coach, team.Id, "שחקן שלישי");
        await GivePlayerAppAccountAsync(p1.PlayerId);
        await GivePlayerAppAccountAsync(p2.PlayerId);
        // p3 deliberately keeps no app account.

        var e1 = await CreateEventAsync(coach, team.Id, HallLocalToUtc(today.AddDays(-8), new TimeOnly(18, 0)));
        var e2 = await CreateEventAsync(coach, team.Id, HallLocalToUtc(today.AddDays(-6), new TimeOnly(18, 0)));
        var e3 = await CreateEventAsync(coach, team.Id, HallLocalToUtc(today.AddDays(-4), new TimeOnly(18, 0)));
        var e4 = await CreateEventAsync(coach, team.Id, HallLocalToUtc(today.AddDays(-2), new TimeOnly(18, 0)));
        // A cancelled event: must not count even though it started and p1 "answered" it.
        var cancelled = await CreateEventAsync(coach, team.Id, HallLocalToUtc(today.AddDays(-1), new TimeOnly(18, 0)), cancelled: true);
        // Inside the date range but in the future: must not count (rule 1 - only events that already started).
        await CreateEventAsync(coach, team.Id, DateTimeOffset.UtcNow.AddDays(1));

        // p1 and p3 joined before e1; p2 joined between e1 and e2, so e1 is not held against p2 (rule 2).
        await SetJoinedAtAsync(team.Id, p1.PlayerId, today.AddDays(-9).ToDateTime(TimeOnly.MinValue));
        await SetJoinedAtAsync(team.Id, p3.PlayerId, today.AddDays(-9).ToDateTime(TimeOnly.MinValue));
        await SetJoinedAtAsync(team.Id, p2.PlayerId, today.AddDays(-7).ToDateTime(TimeOnly.MinValue));

        await AddRsvpAsync(e1, p1.PlayerId, RsvpStatus.Going);
        await AddRsvpAsync(e2, p1.PlayerId, RsvpStatus.Going);
        await AddRsvpAsync(e3, p1.PlayerId, RsvpStatus.Going);
        await AddRsvpAsync(e4, p1.PlayerId, RsvpStatus.NotGoing);
        await AddRsvpAsync(cancelled, p1.PlayerId, RsvpStatus.Going);

        await AddRsvpAsync(e2, p2.PlayerId, RsvpStatus.Going);
        await AddRsvpAsync(e3, p2.PlayerId, RsvpStatus.Maybe);
        // p2 leaves e4 unanswered.

        // p3 never answers anything (no app account).

        var response = await coach.GetAsync(
            $"/api/v1/teams/{team.Id}/rsvp-report?from={today.AddDays(-10):yyyy-MM-dd}&to={today.AddDays(5):yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = (await response.Content.ReadFromJsonAsync<ReportBody>())!;

        Assert.Equal(team.Id, report.TeamId);
        Assert.Equal(4, report.EventCount); // e1..e4 only

        Assert.Equal(3, report.Players.Count);
        Assert.Equal(new[] { p1.PlayerId, p2.PlayerId, p3.PlayerId }, report.Players.Select(p => p.PlayerId));

        var row1 = report.Players[0];
        Assert.Equal(4, row1.EventCount);
        Assert.Equal(3, row1.Going);
        Assert.Equal(1, row1.NotGoing);
        Assert.Equal(0, row1.NoAnswer);
        Assert.Equal(0.75, row1.GoingRate);
        Assert.Equal(1.0, row1.AnswerRate);
        Assert.True(row1.HasAppAccount);

        var row2 = report.Players[1];
        Assert.Equal(3, row2.EventCount); // e1 excluded: joined after it
        Assert.Equal(1, row2.Going);
        Assert.Equal(1, row2.Maybe);
        Assert.Equal(1, row2.NoAnswer);
        Assert.Equal(0.3333, row2.GoingRate);
        Assert.Equal(0.6667, row2.AnswerRate);

        var row3 = report.Players[2];
        Assert.Equal(4, row3.EventCount);
        Assert.Equal(4, row3.NoAnswer);
        Assert.Equal(0.0, row3.GoingRate);
        Assert.Equal(0.0, row3.AnswerRate);
        Assert.False(row3.HasAppAccount);

        // going + notGoing + maybe + noAnswer = eventCount, for every player.
        foreach (var row in report.Players)
        {
            Assert.Equal(row.EventCount, row.Going + row.NotGoing + row.Maybe + row.NoAnswer);
        }
    }

    [Fact]
    public async Task TeamWithoutPlayers_AndRangeWithoutEvents_GiveEmptyLists()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var today = HallToday();

        var response = await coach.GetFromJsonAsync<ReportBody>(
            $"/api/v1/teams/{team.Id}/rsvp-report?from={today.AddDays(-30):yyyy-MM-dd}&to={today:yyyy-MM-dd}");

        Assert.Equal(0, response!.EventCount);
        Assert.Empty(response.Players);
    }

    [Fact]
    public async Task Admin_CanSeeAnyTeamsReport()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var admin = await factory.LoginAsAsync("Admin");
        var team = await CreateTeamAsync(coach);
        var today = HallToday();

        var response = await admin.GetAsync($"/api/v1/teams/{team.Id}/rsvp-report?from={today.AddDays(-5):yyyy-MM-dd}&to={today:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Player", HttpStatusCode.Forbidden)]
    public async Task NonCoachNonAdmin_IsRejected(string? role, HttpStatusCode expected)
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var today = HallToday();
        var client = role is null ? factory.CreateClient() : await factory.LoginAsAsync(role);

        var response = await client.GetAsync($"/api/v1/teams/{team.Id}/rsvp-report?from={today.AddDays(-5):yyyy-MM-dd}&to={today:yyyy-MM-dd}");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task AnotherCoachsTeam_Returns404_SameAsAnUnknownTeam()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var otherCoach = await factory.NewCoachAsync();
        var team = await CreateTeamAsync(coach);
        var today = HallToday();
        var range = $"from={today.AddDays(-5):yyyy-MM-dd}&to={today:yyyy-MM-dd}";

        var byOtherCoach = await otherCoach.GetAsync($"/api/v1/teams/{team.Id}/rsvp-report?{range}");
        var unknownTeam = await coach.GetAsync($"/api/v1/teams/{Guid.NewGuid()}/rsvp-report?{range}");

        Assert.Equal(HttpStatusCode.NotFound, byOtherCoach.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownTeam.StatusCode);
    }

    [Fact]
    public async Task MissingDate_Returns400()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var today = HallToday();

        var response = await coach.GetAsync($"/api/v1/teams/{team.Id}/rsvp-report?to={today:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ToBeforeFrom_Returns400_WithToErrorKey()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var today = HallToday();

        var response = await coach.GetAsync($"/api/v1/teams/{team.Id}/rsvp-report?from={today:yyyy-MM-dd}&to={today.AddDays(-1):yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("to", out _));
    }

    [Fact]
    public async Task RangeOver366Days_Returns400_WithToErrorKey()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var today = HallToday();

        var response = await coach.GetAsync($"/api/v1/teams/{team.Id}/rsvp-report?from={today:yyyy-MM-dd}&to={today.AddDays(366):yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("to", out _));
    }

    [Fact]
    public async Task ExactlyMaxRange_IsAccepted()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var today = HallToday();

        var response = await coach.GetAsync($"/api/v1/teams/{team.Id}/rsvp-report?from={today:yyyy-MM-dd}&to={today.AddDays(365):yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
