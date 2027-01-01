using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

using Courtside.Api.Infrastructure;
using Courtside.Core.Enums;
using Courtside.Data.Persistence;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using static Courtside.Api.IntegrationTests.TestHelpers;

namespace Courtside.Api.IntegrationTests;

/// <summary>
/// One gate per finding of the weekly QA edge-case audits (docs/qa), so none can come back.
/// </summary>
[Collection(nameof(ApiTestGroup))]
public sealed class QaAuditRegressionTests(CourtsideApiFactory factory)
{
    private sealed record IdBody(Guid Id);

    private sealed record TeamBody(Guid Id, string Name);

    private sealed record RosterBody(Guid PlayerId);

    private sealed record SettingsBody(string Name, string OpenTime, string CloseTime, int SlotMinutes, int MinBookingMinutes,
        int CancellationHours, bool RequiresApproval, string PeakStart, string PeakEnd, string? Address);

    private static string Local(DateOnly day, int hour) =>
        day.ToDateTime(new TimeOnly(hour, 0)).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    private static DateOnly FutureDay(int daysAhead) => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(daysAhead));

    private static async Task<Guid> UserIdAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<IdBody>("/api/v1/auth/me"))!.Id;

    // ---- Finding 1: the public demo admin could deactivate accounts, self-promote and close the hall ----

    [Fact]
    public async Task DemoAdmin_CannotChangeUsersCourtsOrHallSettings()
    {
        var demoAdmin = await factory.LoginAsDemoAsync("Admin");
        var coachId = await UserIdAsync(await factory.LoginAsDemoAsync("Coach"));
        var settings = await demoAdmin.GetFromJsonAsync<SettingsBody>("/api/v1/hall-settings");

        Assert.Equal(HttpStatusCode.Forbidden, (await demoAdmin.PatchAsJsonAsync($"/api/v1/users/{coachId}/status", new { isActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await demoAdmin.PatchAsJsonAsync($"/api/v1/users/{coachId}/role", new { role = "Admin" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await demoAdmin.GetAsync("/api/v1/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await demoAdmin.PutAsJsonAsync("/api/v1/hall-settings", settings)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await demoAdmin.PostAsJsonAsync("/api/v1/courts",
            new { name = "Demo vandal", hourlyRate = 100m, isActive = true, sortOrder = 9 })).StatusCode);

        // The demo admin still works as an admin for reading and for bookings.
        Assert.Equal(HttpStatusCode.OK, (await demoAdmin.GetAsync("/api/v1/reports/outstanding-payments")).StatusCode);
    }

    [Fact]
    public async Task DemoAccounts_CannotBeDeactivatedOrDemoted_EvenByARealAdmin()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coachId = await UserIdAsync(await factory.LoginAsDemoAsync("Coach"));

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PatchAsJsonAsync($"/api/v1/users/{coachId}/status", new { isActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PatchAsJsonAsync($"/api/v1/users/{coachId}/role", new { role = "Player" })).StatusCode);
    }

    // ---- Finding 2: five wrong passwords locked the shared demo logins for everyone ----

    [Fact]
    public async Task DemoAccounts_AreNeverLockedOut()
    {
        var client = factory.CreateClient();
        var (email, password) = Demo("Coach");
        for (var i = 0; i < 8; i++)
        {
            var bad = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = $"wrong-{i}" });
            Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        }

        var good = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, good.StatusCode);
    }

    [Fact]
    public async Task RealAccounts_AreStillLockedOut()
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        var client = factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = $"wrong-{i}" });
        }

        var good = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.Locked, good.StatusCode);
    }

    // ---- Finding 3: a spoofed X-Forwarded-For gave every request a fresh rate-limit bucket ----

    [Fact]
    public async Task SpoofedForwardedFor_CannotEscapeTheEdgeLimit()
    {
        using var limited = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateLimiting:GlobalPermitPerMinute", "3");
            b.UseSetting("RateLimiting:EdgePermitPerMinute", "6");
        });
        var client = limited.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 10; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/courts");
            request.Headers.Add("X-Forwarded-For", $"203.0.113.{i + 1}");
            request.Headers.Add("CF-Connecting-IP", "198.51.100.7");
            statuses.Add((await client.SendAsync(request)).StatusCode);
        }

        Assert.Equal(6, statuses.Count(s => s == HttpStatusCode.OK));
        Assert.Equal(4, statuses.Count(s => s == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task VisitorsBehindTheSameEdge_GetTheirOwnClientLimit()
    {
        using var limited = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateLimiting:GlobalPermitPerMinute", "2");
            b.UseSetting("RateLimiting:EdgePermitPerMinute", "1000");
        });
        var client = limited.CreateClient();

        async Task<HttpStatusCode> GetAs(string visitor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/courts");
            request.Headers.Add("X-Forwarded-For", $"{visitor}, 76.76.21.21");
            request.Headers.Add("CF-Connecting-IP", "76.76.21.21"); // one Vercel egress address for everyone
            return (await client.SendAsync(request)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.OK, await GetAs("192.0.2.10"));
        Assert.Equal(HttpStatusCode.OK, await GetAs("192.0.2.10"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAs("192.0.2.10"));
        Assert.Equal(HttpStatusCode.OK, await GetAs("192.0.2.11"));
    }

    // ---- Finding 4: a deactivated user kept working until the access token expired ----

    [Fact]
    public async Task DeactivatedUser_IsRejectedImmediately()
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        var user = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        var userId = await UserIdAsync(user);
        var admin = await factory.LoginAsAsync("Admin");

        (await admin.PatchAsJsonAsync($"/api/v1/users/{userId}/status", new { isActive = false })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await user.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await user.GetAsync("/api/v1/events/mine")).StatusCode);
    }

    // ---- Finding 5: two tabs refreshing at once forked or dropped the session ----

    [Fact]
    public async Task ParallelRefresh_KeepsBothTabsSignedIn_AndLateReuseIsStillTheft()
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var (email, password) = Demo("Player");
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        var cookie = CookieValue(GetRefreshCookie(login)!);

        var both = await Task.WhenAll(Refresh(client, cookie), Refresh(client, cookie));
        Assert.All(both, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        await Task.Delay(TimeSpan.FromSeconds(2.5));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(client, cookie)).StatusCode);
    }

    private static Task<HttpResponseMessage> Refresh(HttpClient client, string cookie)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        request.Headers.Add("Cookie", cookie);
        request.Headers.Add("Origin", CourtsideApiFactory.AllowedOrigin);
        return client.SendAsync(request);
    }

    // ---- Findings 6-8: 500s and validation gaps ----

    [Fact]
    public async Task NumericAreaOutOfRange_Is400_Not500()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var courts = await coach.GetFromJsonAsync<List<IdBody>>("/api/v1/courts");
        var response = await coach.PostAsJsonAsync("/api/v1/bookings",
            new { courtId = courts![0].Id, startLocal = Local(FutureDay(70), 10), durationMinutes = 60, area = 7 });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task KestrelRequestErrors_KeepTheirStatus()
    {
        using var scope = factory.Services.CreateScope();
        var handler = new GlobalExceptionHandler(
            scope.ServiceProvider.GetRequiredService<IProblemDetailsService>(),
            NullLogger<GlobalExceptionHandler>.Instance);
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Response.Body = new MemoryStream();

        await handler.TryHandleAsync(context, new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge), CancellationToken.None);

        Assert.Equal(StatusCodes.Status413PayloadTooLarge, context.Response.StatusCode);
    }

    [Fact]
    public async Task BookingMoreThanAYearAhead_Is400()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var courts = await coach.GetFromJsonAsync<List<IdBody>>("/api/v1/courts");
        var response = await coach.PostAsJsonAsync("/api/v1/bookings",
            new { courtId = courts![0].Id, startLocal = Local(FutureDay(400), 10), durationMinutes = 60 });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PlayerWithFutureBirthDate_Is400()
    {
        var coach = await factory.NewCoachAsync();
        var team = await (await coach.PostAsJsonAsync("/api/v1/teams",
            new { name = $"QA {Guid.NewGuid():N}"[..14], ageGroup = "U14", color = "#22C55E", isActive = true })).Content.ReadFromJsonAsync<TeamBody>();

        var response = await coach.PostAsJsonAsync($"/api/v1/teams/{team!.Id}/players",
            new { fullName = "Future Kid", phone = "0501234567", birthDate = "2030-01-01", role = "Player", privacyNoticeGiven = true });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GamePointsAboveTheTeamScore_Is400()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var teams = await coach.GetFromJsonAsync<List<TeamBody>>("/api/v1/teams/details");
        var team = teams!.First(t => t.Name.StartsWith("הפועל נוער", StringComparison.Ordinal));
        var roster = await coach.GetFromJsonAsync<List<RosterBody>>($"/api/v1/teams/{team.Id}/players");

        var response = await coach.PostAsJsonAsync($"/api/v1/teams/{team.Id}/games", new
        {
            playedOn = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            teamScore = 10,
            opponentScore = 8,
            lines = new[] { new { playerId = roster![0].PlayerId, minutes = 20, points = 50 } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task TurningOffHalves_WithUpcomingHalfBookings_Is409()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var name = $"Q-{Guid.NewGuid():N}"[..14];
        var court = await (await admin.PostAsJsonAsync("/api/v1/courts",
            new { name, hourlyRate = 100m, isActive = true, sortOrder = 700, allowsHalfBooking = true })).Content.ReadFromJsonAsync<IdBody>();
        (await admin.PostAsJsonAsync("/api/v1/bookings",
            new { courtId = court!.Id, startLocal = Local(FutureDay(80), 10), durationMinutes = 60, area = "HalfA" })).EnsureSuccessStatusCode();

        var response = await admin.PutAsJsonAsync($"/api/v1/courts/{court.Id}",
            new { name, hourlyRate = 100m, isActive = true, sortOrder = 700, allowsHalfBooking = false });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ---- Finding 9: a double click sent the same message twice ----

    [Fact]
    public async Task SameMessageTwice_InParallel_IsSentOnce()
    {
        var coach = await factory.NewCoachAsync();
        var team = await (await coach.PostAsJsonAsync("/api/v1/teams",
            new { name = $"QM {Guid.NewGuid():N}"[..14], ageGroup = "U14", color = "#22C55E", isActive = true })).Content.ReadFromJsonAsync<TeamBody>();
        (await coach.PostAsJsonAsync($"/api/v1/teams/{team!.Id}/players",
            new { fullName = "Msg Player", phone = "0507654321", consentMessaging = true, role = "Player", privacyNoticeGiven = true })).EnsureSuccessStatusCode();

        var body = new { teamId = team.Id, body = $"double click {Guid.NewGuid():N}", channels = new[] { "Sms" } };
        var results = await Task.WhenAll(coach.PostAsJsonAsync("/api/v1/messages", body), coach.PostAsJsonAsync("/api/v1/messages", body));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Accepted);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    // ==== Audit of 25.12.2026 ====

    private sealed record PlayerBody(Guid PlayerId, string FullName);

    private sealed record ImportBody(bool Saved, int ImportedCount);

    private sealed record UserPage(List<IdBody> Items);

    private static async Task<(HttpClient Client, Guid Id, string Password)> RegisterAsync(CourtsideApiFactory app, string name = "QA User")
    {
        const string password = "Original-Pass-2026";
        var client = app.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = name, email = $"qa-{Guid.NewGuid():N}@courtside.test", password, acceptedPrivacyPolicy = true });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<AuthBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return (client, body.User.Id, password);
    }

    private static async Task<Guid> NewTeamAsync(HttpClient coach) =>
        (await (await coach.PostAsJsonAsync("/api/v1/teams",
            new { name = $"QW {Guid.NewGuid():N}"[..14], ageGroup = "U14", color = "#22C55E", isActive = true })).Content.ReadFromJsonAsync<TeamBody>())!.Id;

    private static async Task<int> CountPlayersAsync(HttpClient coach, Guid teamId) =>
        (await coach.GetFromJsonAsync<List<PlayerBody>>($"/api/v1/teams/{teamId}/players"))!.Count;

    // ---- Finding 1: the hall could be left without an admin ----

    [Fact]
    public async Task HallAlwaysKeepsARealAdmin()
    {
        // Its own app and database: the test needs to know every admin in the hall.
        await using var hall = new CourtsideApiFactory();
        try
        {
            var first = await hall.LoginAsAsync("Admin");
            var firstId = await UserIdAsync(first);

            // The demo admin is read-only, so it must not count as "another admin".
            var delete = await first.PostAsJsonAsync("/api/v1/me/delete", new { password = CourtsideApiFactory.HallAdminPassword });
            Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);

            var (secondClient, secondId, secondPassword) = await RegisterAsync(hall);
            var secondEmail = (await secondClient.GetFromJsonAsync<UserBody>("/api/v1/auth/me"))!.Email;
            (await first.PatchAsJsonAsync($"/api/v1/users/{secondId}/role", new { role = "Admin" })).EnsureSuccessStatusCode();
            var second = await StaffHelpers.LoginAsync(hall.CreateClient(), secondEmail, secondPassword);

            await Task.WhenAll(
                first.PatchAsJsonAsync($"/api/v1/users/{secondId}/role", new { role = "Player" }),
                second.PatchAsJsonAsync($"/api/v1/users/{firstId}/status", new { isActive = false }));

            await using var scope = hall.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
            Assert.Equal(1, await db.Users.CountAsync(u => u.IsActive && u.Role == UserRole.Admin && !u.Email.EndsWith("@courtside.demo")));
        }
        finally
        {
            await ((IAsyncLifetime)hall).DisposeAsync();
        }
    }

    // ---- Finding 2: a double click saved the same player, or a whole imported file, more than once ----

    [Fact]
    public async Task SamePlayerTwice_InParallel_IsSavedOnce_ButSiblingsMayShareAPhone()
    {
        var coach = await factory.NewCoachAsync();
        var teamId = await NewTeamAsync(coach);
        static object Player(string fullName) => new { fullName, phone = "0507654321", role = "Player", privacyNoticeGiven = true };

        var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/players", Player("Double Click"))));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(2, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.Created, (await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/players", Player("A Sibling"))).StatusCode);
        Assert.Equal(2, await CountPlayersAsync(coach, teamId));
    }

    [Fact]
    public async Task SameRosterFileTwice_InParallel_IsImportedOnce()
    {
        var coach = await factory.NewCoachAsync();
        var teamId = await NewTeamAsync(coach);

        async Task<ImportBody> ImportAsync()
        {
            using var form = new MultipartFormDataContent
            {
                { new ByteArrayContent(Encoding.UTF8.GetBytes("full name,phone\nOne,0501234567\nTwo,0507654321\n")), "file", "roster.csv" },
                { new StringContent("true"), "privacyNoticeGiven" },
            };
            var response = await coach.PostAsync(new Uri($"/api/v1/teams/{teamId}/players/import?dryRun=false", UriKind.Relative), form);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<ImportBody>())!;
        }

        var results = await Task.WhenAll(ImportAsync(), ImportAsync(), ImportAsync());

        Assert.Single(results, r => r is { Saved: true, ImportedCount: 2 });
        Assert.Equal(2, await CountPlayersAsync(coach, teamId));
    }

    // ---- Finding 3: a coach who lost the role still read the team's events ----

    [Fact]
    public async Task CoachOfAnActiveTeam_CannotBecomeAPlayer_UntilTheTeamHasAnotherCoach()
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        var coach = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        var coachId = await UserIdAsync(coach);
        var teamId = await NewTeamAsync(coach);
        var admin = await factory.LoginAsAsync("Admin");
        Task<HttpResponseMessage> SetRole(string role) => admin.PatchAsJsonAsync($"/api/v1/users/{coachId}/role", new { role });

        var blocked = await SetRole("Player");
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("מאמן אחר", (await blocked.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("title").GetString(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await coach.GetAsync($"/api/v1/teams/{teamId}/events")).StatusCode); // still signed in, still the coach

        // An admin can coach too, so moving between the two staff roles leaves no team without a coach.
        (await SetRole("Admin")).EnsureSuccessStatusCode();
        (await SetRole("Coach")).EnsureSuccessStatusCode();

        (await PutTeamAsync(admin, teamId, isActive: true, await UserIdAsync(admin))).EnsureSuccessStatusCode();
        (await SetRole("Player")).EnsureSuccessStatusCode();
        var demoted = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        Assert.Equal(HttpStatusCode.NotFound, (await demoted.GetAsync($"/api/v1/teams/{teamId}/events")).StatusCode);
    }

    [Fact]
    public async Task InactiveTeam_LosesItsCoach_AndNeedsAnotherOneToComeBack()
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        var coach = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        var teamId = await NewTeamAsync(coach);
        var admin = await factory.LoginAsAsync("Admin");
        (await PutTeamAsync(admin, teamId, isActive: false, null)).EnsureSuccessStatusCode();
        (await admin.PatchAsJsonAsync($"/api/v1/users/{await UserIdAsync(coach)}/role", new { role = "Player" })).EnsureSuccessStatusCode();

        // The team row still names the demoted coach, which must not give them access.
        var demoted = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        Assert.Equal(HttpStatusCode.NotFound, (await demoted.GetAsync($"/api/v1/teams/{teamId}/events")).StatusCode);

        Assert.Equal(HttpStatusCode.Conflict, (await PutTeamAsync(admin, teamId, isActive: true, null)).StatusCode);
        (await PutTeamAsync(admin, teamId, isActive: true, await UserIdAsync(admin))).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task AssigningATeamWhileItsCoachIsDemoted_NeverLeavesATeamWithoutACoach()
    {
        var admin = await factory.LoginAsAsync("Admin");
        for (var round = 0; round < 8; round++)
        {
            var (email, password) = await factory.NewCoachCredentialsAsync();
            var coachId = await UserIdAsync(await StaffHelpers.LoginAsync(factory.CreateClient(), email, password));

            var results = await Task.WhenAll(
                admin.PostAsJsonAsync("/api/v1/teams", new { name = $"Race {Guid.NewGuid():N}"[..30], color = "#112233", isActive = true, coachUserId = coachId }),
                admin.PatchAsJsonAsync($"/api/v1/users/{coachId}/role", new { role = "Player" }));

            // Exactly one wins: the team is saved and the demotion refused, or the other way round.
            Assert.Single(results, r => r.IsSuccessStatusCode);
        }
    }

    private static Task<HttpResponseMessage> PutTeamAsync(HttpClient client, Guid teamId, bool isActive, Guid? coachUserId) =>
        client.PutAsJsonAsync($"/api/v1/teams/{teamId}", new { name = $"T {teamId:N}"[..30], color = "#112233", isActive, coachUserId });

    // ---- Finding 4: a deleted account could be reactivated and promoted ----

    [Fact]
    public async Task DeletedAccount_IsGoneForTheAdminToo()
    {
        var name = $"Leaver {Guid.NewGuid():N}";
        var (client, id, password) = await RegisterAsync(factory, name);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/v1/me/delete", new { password })).StatusCode);
        var admin = await factory.LoginAsAsync("Admin");

        Assert.Equal(HttpStatusCode.NotFound, (await admin.PatchAsJsonAsync($"/api/v1/users/{id}/status", new { isActive = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PatchAsJsonAsync($"/api/v1/users/{id}/role", new { role = "Admin" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/v1/users/{id}/player-candidates")).StatusCode);
        Assert.Empty((await admin.GetFromJsonAsync<UserPage>($"/api/v1/users?search=deleted-{id:N}"))!.Items);
    }

    // ---- Findings 5-8: valid or odd input that ended in a 500 ----

    [Theory]
    [InlineData("/api/v1/audit")]
    [InlineData("/api/v1/bookings")]
    [InlineData("/api/v1/teams/{team}/events")]
    public async Task TimesWithAUtcOffset_AreAccepted(string path)
    {
        var admin = await factory.LoginAsAsync("Admin");
        var url = path.Replace("{team}", (await NewTeamAsync(admin)).ToString(), StringComparison.Ordinal);
        var response = await admin.GetAsync($"{url}?from=2027-01-01T00:00:00%2B02:00&to=2027-01-08T00:00:00%2B02:00");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/reports/utilization?from=9999-12-31&to=9999-12-31")]
    [InlineData("/api/v1/teams/{team}/rsvp-report?from=9999-12-31&to=9999-12-31")]
    [InlineData("/api/v1/teams/{team}/rsvp-report?from=0001-01-01&to=0001-01-01")]
    [InlineData("/api/v1/bookings?from=9999-12-31T23:59:59Z")]
    [InlineData("/api/v1/teams/{team}/events?from=9999-12-31T23:59:59Z")]
    [InlineData("/api/v1/holidays?from=9999-12-01&to=9999-12-31")]
    [InlineData("/api/v1/users?search=%00")]
    [InlineData("/api/v1/audit?action=a%00b")]
    public async Task ImpossibleQueryValues_Are400_Not500(string path)
    {
        var admin = await factory.LoginAsAsync("Admin");
        var url = path.Contains("{team}", StringComparison.Ordinal)
            ? path.Replace("{team}", (await NewTeamAsync(admin)).ToString(), StringComparison.Ordinal)
            : path;
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData("bookings")]
    [InlineData("series")]
    [InlineData("event")]
    public async Task DatesAtTheEndOfTheCalendar_InABody_Are400(string kind)
    {
        var coach = await factory.NewCoachAsync();
        var teamId = await NewTeamAsync(coach);
        var courtId = (await coach.GetFromJsonAsync<List<IdBody>>("/api/v1/courts"))![0].Id;
        var response = kind switch
        {
            "bookings" => await coach.PostAsJsonAsync("/api/v1/bookings",
                new { courtId, startLocal = "9999-12-31T23:00:00", durationMinutes = 120, area = "Full" }),
            "series" => await coach.PostAsJsonAsync("/api/v1/bookings/series",
                new { courtId, dayOfWeek = "Friday", startTime = "10:00:00", durationMinutes = 60, fromDate = "9999-12-01", toDate = "9999-12-31", area = "Full" }),
            _ => await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events",
                new { type = "Practice", title = "x", startLocal = "9999-12-31T23:00:00", durationMinutes = 120 }),
        };
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task NulCharacterInText_Is400()
    {
        var coach = await factory.NewCoachAsync();
        var response = await coach.PostAsJsonAsync("/api/v1/teams", new { name = "a\0b", ageGroup = "U14", color = "#22C55E", isActive = true });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/users")]
    [InlineData("/api/v1/audit")]
    public async Task HugePageNumber_IsAnEmptyPage(string path)
    {
        var admin = await factory.LoginAsAsync("Admin");
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"{path}?page=2147483647&pageSize=100")).StatusCode);
    }

    // ---- Finding 9: paging repeated some users and skipped others who share a name ----

    [Fact]
    public async Task PagingThroughUsersWithTheSameName_ListsEachOnce()
    {
        var name = $"Same {Guid.NewGuid():N}";
        for (var i = 0; i < 6; i++)
        {
            await RegisterAsync(factory, name);
        }
        var admin = await factory.LoginAsAsync("Admin");

        var ids = new List<Guid>();
        for (var page = 1; page <= 6; page++)
        {
            ids.AddRange((await admin.GetFromJsonAsync<UserPage>($"/api/v1/users?search={Uri.EscapeDataString(name)}&page={page}&pageSize=1"))!.Items.Select(u => u.Id));
        }
        Assert.Equal(6, ids.Distinct().Count());
    }

    // ==== Audit of 1.1.2027 ====

    private sealed record EventBody(Guid Id, string Title, DateTimeOffset StartUtc, int GoingCount, bool IsCancelled);

    private sealed record GameBody(Guid Id, string? Opponent);

    private sealed record ErrorsBody(Dictionary<string, string[]> Errors);

    private static object Practice(DateOnly day, string title = "QA practice", string? location = null) =>
        new { type = "Practice", title, startLocal = Local(day, 18), durationMinutes = 60, location };

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<Guid> AddPlayerAsync(HttpClient coach, Guid teamId) =>
        (await ReadAsync<RosterBody>(await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/players",
            new { fullName = $"QA {Guid.NewGuid():N}"[..14], phone = "0507654321", role = "Player", privacyNoticeGiven = true }))).PlayerId;

    /// <summary>A new account, connected to a roster card by the hall admin.</summary>
    private async Task<HttpClient> LoginForCardAsync(Guid playerId)
    {
        var email = $"card-{Guid.NewGuid():N}@courtside.test";
        const string password = "Another!Player2026";
        (await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register", new { fullName = "QA Player", email, password, acceptedPrivacyPolicy = true }))
            .EnsureSuccessStatusCode();
        var player = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        var admin = await factory.LoginAsAsync("Admin");
        (await admin.PutAsJsonAsync($"/api/v1/users/{await UserIdAsync(player)}/player", new { playerId })).EnsureSuccessStatusCode();
        return player;
    }

    private static async Task<EventBody> EventOnAsync(HttpClient coach, Guid teamId, Guid eventId, DateTimeOffset startUtc) =>
        (await coach.GetFromJsonAsync<List<EventBody>>(
            $"/api/v1/teams/{teamId}/events?from={startUtc.AddHours(-1):yyyy-MM-ddTHH:mm:ssZ}&to={startUtc.AddHours(2):yyyy-MM-ddTHH:mm:ssZ}"))!.Single(e => e.Id == eventId);

    // ---- Findings 1-2: a double click saved the same game or event more than once ----

    [Fact]
    public async Task SameGameTwice_InParallel_IsSavedOnce_ButASecondGameThatDayIsKept()
    {
        var coach = await factory.NewCoachAsync();
        var teamId = await NewTeamAsync(coach);
        var playerId = await AddPlayerAsync(coach, teamId);
        object Game(int points, string opponent = "Rivals", int teamScore = 60) => new
        {
            playedOn = FutureDay(-3).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            opponent,
            teamScore,
            opponentScore = 50,
            lines = new[] { new { playerId, minutes = 20, points } },
        };

        var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/games", Game(11))));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(2, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        foreach (var different in new[] { Game(12), Game(11, opponent: "Others"), Game(11, teamScore: 61) })
        {
            Assert.Equal(HttpStatusCode.Created, (await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/games", different)).StatusCode);
        }
        Assert.Equal(4, (await coach.GetFromJsonAsync<List<GameBody>>($"/api/v1/teams/{teamId}/games"))!.Count);
    }

    [Fact]
    public async Task SameEventTwice_InParallel_IsSavedOnce_AndCanBeCreatedAgainAfterACancellation()
    {
        var coach = await factory.NewCoachAsync();
        var teamId = await NewTeamAsync(coach);
        var practice = Practice(FutureDay(20));

        var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events", practice)));

        var created = Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(2, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        var startLocal = Local(FutureDay(20), 18);
        foreach (var different in new object[]
        {
            Practice(FutureDay(20), "Another"),
            new { type = "Practice", title = "QA practice", startLocal, durationMinutes = 90 },
            new { type = "Game", title = "QA practice", startLocal, durationMinutes = 60 },
        })
        {
            Assert.Equal(HttpStatusCode.Created, (await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events", different)).StatusCode);
        }

        var id = (await ReadAsync<EventBody>(created)).Id;
        (await coach.PostAsync(new Uri($"/api/v1/events/{id}/cancel", UriKind.Relative), null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Created, (await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events", practice)).StatusCode);
    }

    // ---- Finding 3: changing an event's time kept answers that were given for the old time ----

    [Fact]
    public async Task ChangingAnEventsStart_ClearsItsAnswers_ButOtherEditsKeepThem()
    {
        var coach = await factory.NewCoachAsync();
        var teamId = await NewTeamAsync(coach);
        var player = await LoginForCardAsync(await AddPlayerAsync(coach, teamId));
        var created = await ReadAsync<EventBody>(await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events", Practice(FutureDay(20))));
        (await player.PutAsJsonAsync($"/api/v1/events/{created.Id}/rsvp", new { status = "Going", startUtc = created.StartUtc })).EnsureSuccessStatusCode();

        var renamed = await ReadAsync<EventBody>(await coach.PutAsJsonAsync($"/api/v1/events/{created.Id}", Practice(FutureDay(20), "Renamed", "Gym B")));
        Assert.Equal(1, renamed.GoingCount);

        var moved = await ReadAsync<EventBody>(await coach.PutAsJsonAsync($"/api/v1/events/{created.Id}", Practice(FutureDay(22))));
        Assert.Equal(0, moved.GoingCount);
        Assert.Equal(0, (await EventOnAsync(coach, teamId, created.Id, moved.StartUtc)).GoingCount);
    }

    [Fact]
    public async Task AnswerRacingWithATimeChange_NeverCountsForTheNewTime()
    {
        var coach = await factory.NewCoachAsync();
        var teamId = await NewTeamAsync(coach);
        var player = await LoginForCardAsync(await AddPlayerAsync(coach, teamId));
        var current = await ReadAsync<EventBody>(await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events", Practice(FutureDay(20))));

        for (var day = 21; day < 27; day++)
        {
            var answer = player.PutAsJsonAsync($"/api/v1/events/{current.Id}/rsvp", new { status = "Going", startUtc = current.StartUtc });
            var move = coach.PutAsJsonAsync($"/api/v1/events/{current.Id}", Practice(FutureDay(day)));
            await Task.WhenAll(answer, move);

            Assert.True((await answer).StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict);
            current = await ReadAsync<EventBody>(await move);
            Assert.Equal(0, (await EventOnAsync(coach, teamId, current.Id, current.StartUtc)).GoingCount);
        }
    }

    // ---- Finding 4: a player who left the team was still counted as coming ----

    [Fact]
    public async Task LeavingATeam_RemovesTheUpcomingAnswers_ButKeepsThoseOfOtherTeams()
    {
        var coach = await factory.NewCoachAsync();
        var (left, stays) = (await NewTeamAsync(coach), await NewTeamAsync(coach));
        var playerId = await AddPlayerAsync(coach, left);
        (await coach.PostAsJsonAsync($"/api/v1/teams/{stays}/players", new { playerId, role = "Player" })).EnsureSuccessStatusCode();
        var player = await LoginForCardAsync(playerId);
        var events = new Dictionary<Guid, EventBody>();
        foreach (var teamId in new[] { left, stays })
        {
            events[teamId] = await ReadAsync<EventBody>(await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events", Practice(FutureDay(20))));
            (await player.PutAsJsonAsync($"/api/v1/events/{events[teamId].Id}/rsvp", new { status = "Going" })).EnsureSuccessStatusCode();
        }

        (await coach.DeleteAsync(new Uri($"/api/v1/teams/{left}/players/{playerId}", UriKind.Relative))).EnsureSuccessStatusCode();

        Assert.Equal(0, (await EventOnAsync(coach, left, events[left].Id, events[left].StartUtc)).GoingCount);
        Assert.Equal(1, (await EventOnAsync(coach, stays, events[stays].Id, events[stays].StartUtc)).GoingCount);
    }

    /// <summary>Answers to events that already took place are history: leaving the team or correcting the time keeps them.</summary>
    [Fact]
    public async Task AnswersToPastEvents_AreKept()
    {
        var coach = await factory.NewCoachAsync();
        var teamId = await NewTeamAsync(coach);
        var playerId = await AddPlayerAsync(coach, teamId);
        var player = await LoginForCardAsync(playerId);
        var created = await ReadAsync<EventBody>(await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events", Practice(FutureDay(20))));
        (await player.PutAsJsonAsync($"/api/v1/events/{created.Id}/rsvp", new { status = "Going" })).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<CourtsideDbContext>().TeamEvents.Where(e => e.Id == created.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.StartUtc, e => e.StartUtc.AddDays(-25))
                    .SetProperty(e => e.EndUtc, e => e.EndUtc.AddDays(-25)));
        }

        var corrected = await ReadAsync<EventBody>(await coach.PutAsJsonAsync($"/api/v1/events/{created.Id}", Practice(FutureDay(-4))));
        Assert.Equal(1, corrected.GoingCount);

        (await coach.DeleteAsync(new Uri($"/api/v1/teams/{teamId}/players/{playerId}", UriKind.Relative))).EnsureSuccessStatusCode();
        Assert.Equal(1, (await EventOnAsync(coach, teamId, created.Id, corrected.StartUtc)).GoingCount);
    }

    [Fact]
    public async Task AnswerRacingWithLeavingTheTeam_IsNeverCounted()
    {
        var coach = await factory.NewCoachAsync();
        var teamId = await NewTeamAsync(coach);
        var playerId = await AddPlayerAsync(coach, teamId);
        var player = await LoginForCardAsync(playerId);
        var created = await ReadAsync<EventBody>(await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events", Practice(FutureDay(20))));

        for (var round = 0; round < 6; round++)
        {
            var answer = player.PutAsJsonAsync($"/api/v1/events/{created.Id}/rsvp", new { status = "Going" });
            var leave = coach.DeleteAsync(new Uri($"/api/v1/teams/{teamId}/players/{playerId}", UriKind.Relative));
            await Task.WhenAll(answer, leave);

            Assert.True((await answer).StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound);
            Assert.Equal(HttpStatusCode.NoContent, (await leave).StatusCode);
            Assert.Equal(0, (await EventOnAsync(coach, teamId, created.Id, created.StartUtc)).GoingCount);
            var admin = await factory.LoginAsAsync("Admin");
            (await admin.PostAsJsonAsync($"/api/v1/teams/{teamId}/players", new { playerId, role = "Player" })).EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task AnotherCoachsEvent_CannotBeEdited()
    {
        var coach = await factory.NewCoachAsync();
        var created = await ReadAsync<EventBody>(await coach.PostAsJsonAsync($"/api/v1/teams/{await NewTeamAsync(coach)}/events", Practice(FutureDay(20))));
        var other = await factory.NewCoachAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/v1/events/{created.Id}", Practice(FutureDay(21)))).StatusCode);
    }

    // ---- Finding 5: a cancelled event could still be edited ----

    [Fact]
    public async Task CancelledEvent_CannotBeEdited()
    {
        var coach = await factory.NewCoachAsync();
        var teamId = await NewTeamAsync(coach);
        var created = await ReadAsync<EventBody>(await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events", Practice(FutureDay(20))));
        (await coach.PostAsync(new Uri($"/api/v1/events/{created.Id}/cancel", UriKind.Relative), null)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Conflict, (await coach.PutAsJsonAsync($"/api/v1/events/{created.Id}", Practice(FutureDay(21)))).StatusCode);
    }

    // ---- Finding 6: some validation messages were English on a Hebrew screen ----

    [Fact]
    public async Task ValidationMessages_AreHebrewInHebrew()
    {
        var coach = await factory.NewCoachAsync();
        var teamId = await NewTeamAsync(coach);
        coach.DefaultRequestHeaders.AcceptLanguage.ParseAdd("he");

        string[] sms = ["Sms"];
        var responses = new[]
        {
            await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events", Practice(FutureDay(-5))),
            await coach.GetAsync($"/api/v1/teams/{teamId}/events?from=2027-01-01T00:00:00Z&to=2028-01-01T00:00:00Z"),
            await coach.GetAsync($"/api/v1/teams/{teamId}/rsvp-report?from=2026-12-02&to=2026-12-01"),
            await coach.PostAsJsonAsync("/api/v1/messages", new { teamId, body = "hi", channels = sms }),
        };
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var messages = (await response.Content.ReadFromJsonAsync<ErrorsBody>())!.Errors.Values.SelectMany(m => m).ToList();
            Assert.NotEmpty(messages);
            Assert.All(messages, m => Assert.DoesNotMatch("[A-Za-z{}]", m));
        }
    }
}
