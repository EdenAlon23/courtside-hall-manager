using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using Courtside.Api.Infrastructure;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using static Courtside.Api.IntegrationTests.TestHelpers;

namespace Courtside.Api.IntegrationTests;

/// <summary>
/// One gate per finding of the QA edge-case audit (docs/qa/2026-12-19-edge-case-audit.md), so none can come back.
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
}
