using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Courtside.Api.IntegrationTests;

/// <summary>
/// Integration coverage for the week-availability contract (`GET /api/v1/availability/week`): anonymous access,
/// validation, not-found, and agreement with the existing day endpoint `GET /api/v1/availability`.
/// </summary>
[Collection(nameof(ApiTestGroup))]
public sealed class WeekAvailabilityEndpointsTests(CourtsideApiFactory factory)
{
    private sealed record CourtBody(Guid Id, string Name, bool AllowsHalfBooking);

    private sealed record TeamBody(Guid Id, string Name, Guid CoachUserId);

    private sealed record WeekHourBody(int Hour, string Status);

    private sealed record WeekDayBody(DateOnly Date, List<WeekHourBody> Hours);

    private sealed record WeekBody(DateOnly Start, Guid CourtId, string CourtName, bool AllowsHalfBooking, List<WeekDayBody> Days);

    private sealed record SlotBody(DateTime StartLocal, bool IsAvailable, bool HalfAAvailable, bool HalfBAvailable, bool HalfABooked, bool HalfBBooked);

    private sealed record CourtAvailabilityBody(Guid CourtId, List<SlotBody> Slots);

    private sealed record AvailabilityBody(List<CourtAvailabilityBody> Courts);

    private static DateOnly FutureDay(int daysAhead) => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(daysAhead));

    private static async Task<Guid> NewCourtAsync(HttpClient admin, bool isActive = true, bool allowsHalf = true)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/courts",
            new { name = $"W-{Guid.NewGuid():N}"[..14], hourlyRate = 100m, isActive, sortOrder = 700, allowsHalfBooking = allowsHalf });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CourtBody>())!.Id;
    }

    private static object Booking(Guid courtId, DateOnly day, int hour, string area, int minutes = 60, Guid? teamId = null, string? notes = null) =>
        new
        {
            courtId,
            teamId,
            startLocal = day.ToDateTime(new TimeOnly(hour, 0)).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture),
            durationMinutes = minutes,
            area,
            notes,
        };

    [Fact]
    public async Task WeekEndpoint_IsPublic_AndReturnsSevenDaysInOrder()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var start = FutureDay(70);

        var week = await factory.CreateClient().GetFromJsonAsync<WeekBody>(
            new Uri($"/api/v1/availability/week?start={start:yyyy-MM-dd}&courtId={courtId}", UriKind.Relative));

        Assert.Equal(start, week!.Start);
        Assert.Equal(courtId, week.CourtId);
        Assert.Equal(7, week.Days.Count);
        for (var i = 0; i < 7; i++)
        {
            Assert.Equal(start.AddDays(i), week.Days[i].Date);
        }
    }

    [Fact]
    public async Task WeekEndpoint_StartOutOfRange_Returns400WithStartErrorKey()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);

        var response = await factory.CreateClient().GetAsync(
            new Uri($"/api/v1/availability/week?start=9999-12-31&courtId={courtId}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("start", out _));
    }

    [Fact]
    public async Task WeekEndpoint_MissingStart_Returns400()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);

        var response = await factory.CreateClient().GetAsync(
            new Uri($"/api/v1/availability/week?courtId={courtId}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task WeekEndpoint_MissingCourtId_Returns400()
    {
        var response = await factory.CreateClient().GetAsync(
            new Uri($"/api/v1/availability/week?start={FutureDay(10):yyyy-MM-dd}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task WeekEndpoint_MalformedStart_Returns400()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);

        var response = await factory.CreateClient().GetAsync(
            new Uri($"/api/v1/availability/week?start=not-a-date&courtId={courtId}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task WeekEndpoint_UnknownCourtId_Returns404()
    {
        var response = await factory.CreateClient().GetAsync(
            new Uri($"/api/v1/availability/week?start={FutureDay(10):yyyy-MM-dd}&courtId={Guid.NewGuid()}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task WeekEndpoint_InactiveCourtId_Returns404()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin, isActive: false);

        var response = await factory.CreateClient().GetAsync(
            new Uri($"/api/v1/availability/week?start={FutureDay(11):yyyy-MM-dd}&courtId={courtId}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task WeekEndpoint_AgreesWithDayEndpoint_ForADayWithAHalfCourtBooking()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin, allowsHalf: true);
        var day = FutureDay(72);
        // Half A booked for the whole hour 10: the whole court can never be booked (not Free), but half B still
        // can (not Taken either) -> the hour must come out Partial on both endpoints.
        (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10, "HalfA"))).EnsureSuccessStatusCode();

        var anon = factory.CreateClient();
        var dayResponse = await anon.GetFromJsonAsync<AvailabilityBody>(
            new Uri($"/api/v1/availability?date={day:yyyy-MM-dd}&courtId={courtId}", UriKind.Relative));
        var weekResponse = await anon.GetFromJsonAsync<WeekBody>(
            new Uri($"/api/v1/availability/week?start={day:yyyy-MM-dd}&courtId={courtId}", UriKind.Relative));

        var daySlots = dayResponse!.Courts.Single().Slots;
        var weekDay = weekResponse!.Days.Single(d => d.Date == day);

        foreach (var hourGroup in daySlots.GroupBy(s => s.StartLocal.Hour))
        {
            var expected = ExpectedStatus([.. hourGroup]);
            var actual = weekDay.Hours.Single(h => h.Hour == hourGroup.Key).Status;
            Assert.Equal(expected, actual);
        }

        // The booked hour must specifically be Partial (not Free, not Taken), the crux of the agreement check.
        Assert.Equal("Partial", weekDay.Hours.Single(h => h.Hour == 10).Status);
        // An hour with no booking at all, on the same future day, must be Free on both endpoints.
        Assert.Equal("Free", weekDay.Hours.Single(h => h.Hour == 11).Status);
        Assert.All(daySlots.Where(s => s.StartLocal.Hour == 11), s => Assert.True(s.IsAvailable));
    }

    /// <summary>
    /// Independently re-derives the week contract's hour status from the day endpoint's slot-level flags (not by
    /// calling production code), for a future day where "Unavailable" (past, no booking) cannot occur.
    /// </summary>
    private static string ExpectedStatus(IReadOnlyList<SlotBody> hourSlots)
    {
        if (hourSlots.All(s => s.IsAvailable))
        {
            return "Free";
        }

        if (hourSlots.Any(s => s.IsAvailable || s.HalfAAvailable || s.HalfBAvailable))
        {
            return "Partial";
        }

        return "Taken";
    }

    [Fact]
    public async Task WeekEndpoint_NeverContainsPlayerOrUserNames()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var courtId = await NewCourtAsync(admin);
        var day = FutureDay(73);
        var teamName = $"Secret-Team-{Guid.NewGuid():N}";
        var secretNotes = $"Secret-Notes-{Guid.NewGuid():N}";
        var team = await coach.PostAsJsonAsync("/api/v1/teams", new { name = teamName, ageGroup = (string?)null, color = "#112233", isActive = true, coachUserId = (Guid?)null });
        team.EnsureSuccessStatusCode();
        var teamId = (await team.Content.ReadFromJsonAsync<TeamBody>())!.Id;
        (await coach.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 9, "Full", teamId: teamId, notes: secretNotes)))
            .EnsureSuccessStatusCode();

        var response = await factory.CreateClient().GetAsync(
            new Uri($"/api/v1/availability/week?start={day:yyyy-MM-dd}&courtId={courtId}", UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(teamName, body, StringComparison.Ordinal);
        Assert.DoesNotContain(secretNotes, body, StringComparison.Ordinal);
        Assert.DoesNotContain("Hall Admin", body, StringComparison.Ordinal);
        Assert.DoesNotContain(teamId.ToString(), body, StringComparison.OrdinalIgnoreCase);
        // Only the fields the contract allows: start, courtId, courtName, allowsHalfBooking, days[].date/hours[].hour/status.
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var topLevelNames = root.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
        Assert.Equal(["allowsHalfBooking", "courtId", "courtName", "days", "start"], topLevelNames);
        foreach (var dayElement in root.GetProperty("days").EnumerateArray())
        {
            var dayNames = dayElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
            Assert.Equal(["date", "hours"], dayNames);
            foreach (var hourElement in dayElement.GetProperty("hours").EnumerateArray())
            {
                var hourNames = hourElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
                Assert.Equal(["hour", "status"], hourNames);
            }
        }
    }
}
