using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Courtside.Core.Enums;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Courtside.Api.IntegrationTests;

[Collection(nameof(ApiTestGroup))]
public sealed class UtilizationReportEndpointsTests(CourtsideApiFactory factory)
{
    private sealed record CourtBody(Guid Id, string Name, bool IsActive);

    private sealed record HallSettingsBody(TimeOnly OpenTime, TimeOnly CloseTime);

    private sealed record SummaryBody(double BookedHours, double AvailableHours, double Utilization);

    private sealed record CourtRowBody(Guid CourtId, double BookedHours, double AvailableHours, double Utilization);

    private sealed record CellBody(string DayOfWeek, int Hour, double BookedHours, double AvailableHours, double Utilization);

    private sealed record ReportBody(DateOnly From, DateOnly To, SummaryBody Total, List<CourtRowBody> Courts, List<CellBody> Cells);

    /// <summary>Far enough ahead to never collide with other tests' bookings (which stay within ~60 days).</summary>
    private static DateOnly FarDay(int offset) => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(300 + offset));

    private static async Task<Guid> NewCourtAsync(HttpClient admin, bool allowsHalfBooking = true)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/courts",
            new { name = $"U-{Guid.NewGuid():N}"[..14], hourlyRate = 100m, isActive = true, sortOrder = 900, allowsHalfBooking });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CourtBody>())!.Id;
    }

    private static object FullBooking(Guid courtId, DateOnly day, int hour, int minute, int minutes) =>
        new { courtId, startLocal = $"{day:yyyy-MM-dd}T{hour:00}:{minute:00}", durationMinutes = minutes, notes = "u-test" };

    private static object AreaBooking(Guid courtId, DateOnly day, int hour, int minutes, string area) =>
        new { courtId, startLocal = $"{day:yyyy-MM-dd}T{hour:00}:00", durationMinutes = minutes, notes = "u-test", area };

    private static async Task<HallSettingsBody> GetHallSettingsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<HallSettingsBody>("/api/v1/hall-settings"))!;

    [Fact]
    public async Task BookingSplitsAcrossHours_AndHalfCourtCountsAsHalf()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var settings = await GetHallSettingsAsync(admin);
        var dailyOpenHours = (settings.CloseTime.ToTimeSpan() - settings.OpenTime.ToTimeSpan()).TotalHours;
        var courtId = await NewCourtAsync(admin);
        var day = FarDay(1);

        // 18:30-20:00 full court: 0.5 to hour 18, 1.0 to hour 19 (contract example).
        (await admin.PostAsJsonAsync("/api/v1/bookings", FullBooking(courtId, day, 18, 30, 90))).EnsureSuccessStatusCode();
        // 10:00-11:00 on half A: 0.5 to hour 10.
        (await admin.PostAsJsonAsync("/api/v1/bookings", AreaBooking(courtId, day, 10, 60, "HalfA"))).EnsureSuccessStatusCode();

        var report = await admin.GetFromJsonAsync<ReportBody>($"/api/v1/reports/utilization?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}&courtId={courtId}");

        Assert.Equal(day, report!.From);
        Assert.Equal(day, report.To);
        Assert.Equal(0.5, report.Cells.Single(c => c.Hour == 18).BookedHours);
        Assert.Equal(1.0, report.Cells.Single(c => c.Hour == 19).BookedHours);
        Assert.Equal(0.5, report.Cells.Single(c => c.Hour == 10).BookedHours);
        Assert.All(report.Cells.Where(c => c.Hour is not (18 or 19 or 10)), c => Assert.Equal(0, c.BookedHours));
        Assert.Equal(day.DayOfWeek.ToString(), report.Cells[0].DayOfWeek);

        var row = report.Courts.Single(c => c.CourtId == courtId);
        Assert.Equal(2.0, row.BookedHours);
        Assert.Equal(Math.Round(dailyOpenHours, 2), row.AvailableHours);
        Assert.Equal(2.0, report.Total.BookedHours);
        Assert.Equal(Math.Round(dailyOpenHours, 2), report.Total.AvailableHours);
        Assert.Equal(Math.Round(2.0 / dailyOpenHours, 4), report.Total.Utilization);
    }

    [Fact]
    public async Task HalfAAndHalfBBookings_SameCourtSameHour_AddUpToOneBookedHour()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var day = FarDay(10);

        // Two half-court bookings, one on each half, same court and same hour: together they fill the court
        // (1.0 booked hour), not 2.0 (double-counted) and not 0.5 each treated as unrelated partial credit.
        (await admin.PostAsJsonAsync("/api/v1/bookings", AreaBooking(courtId, day, 14, 60, "HalfA"))).EnsureSuccessStatusCode();
        (await admin.PostAsJsonAsync("/api/v1/bookings", AreaBooking(courtId, day, 14, 60, "HalfB"))).EnsureSuccessStatusCode();

        var report = await admin.GetFromJsonAsync<ReportBody>($"/api/v1/reports/utilization?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}&courtId={courtId}");

        Assert.Equal(1.0, report!.Cells.Single(c => c.Hour == 14).BookedHours);
        var row = report.Courts.Single(c => c.CourtId == courtId);
        Assert.Equal(1.0, row.BookedHours);
        Assert.Equal(1.0, report.Total.BookedHours);
    }

    [Fact]
    public async Task PendingAndCancelledBookings_AreExcluded()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var day = FarDay(2);
        var pending = await (await admin.PostAsJsonAsync("/api/v1/bookings", FullBooking(courtId, day, 9, 0, 60))).Content.ReadFromJsonAsync<Dictionary<string, object>>();
        var confirmedToCancel = await (await admin.PostAsJsonAsync("/api/v1/bookings", FullBooking(courtId, day, 12, 0, 60))).Content.ReadFromJsonAsync<Dictionary<string, object>>();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var row = await db.Bookings.SingleAsync(b => b.Id == Guid.Parse(pending!["id"].ToString()!));
        row.Status = BookingStatus.Pending;
        await db.SaveChangesAsync();
        (await admin.PostAsJsonAsync($"/api/v1/bookings/{confirmedToCancel!["id"]}/cancel", new { reason = "test" })).EnsureSuccessStatusCode();

        var report = await admin.GetFromJsonAsync<ReportBody>($"/api/v1/reports/utilization?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}&courtId={courtId}");

        Assert.Equal(0, report!.Total.BookedHours);
        Assert.All(report.Cells, c => Assert.Equal(0, c.BookedHours));
    }

    [Fact]
    public async Task CourtsList_AlwaysIncludesEveryActiveCourt_RegardlessOfFilter()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtA = await NewCourtAsync(admin);
        var courtB = await NewCourtAsync(admin);
        var day = FarDay(3);

        var report = await admin.GetFromJsonAsync<ReportBody>($"/api/v1/reports/utilization?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}&courtId={courtB}");

        Assert.Contains(report!.Courts, c => c.CourtId == courtA);
        Assert.Contains(report.Courts, c => c.CourtId == courtB);
    }

    [Fact]
    public async Task InactiveOrUnknownCourt_Returns404()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var day = FarDay(4);
        var inactiveId = await NewCourtAsync(admin);
        (await admin.PutAsJsonAsync($"/api/v1/courts/{inactiveId}",
            new { name = $"X-{Guid.NewGuid():N}"[..14], hourlyRate = 100m, isActive = false, sortOrder = 900, allowsHalfBooking = true })).EnsureSuccessStatusCode();

        var unknown = await admin.GetAsync($"/api/v1/reports/utilization?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}&courtId={Guid.NewGuid()}");
        var inactive = await admin.GetAsync($"/api/v1/reports/utilization?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}&courtId={inactiveId}");

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inactive.StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Coach", HttpStatusCode.Forbidden)]
    [InlineData("Player", HttpStatusCode.Forbidden)]
    public async Task NonAdmin_IsRejected(string? role, HttpStatusCode expected)
    {
        var client = role is null ? factory.CreateClient() : await factory.LoginAsAsync(role);
        var day = FarDay(5);

        var response = await client.GetAsync($"/api/v1/reports/utilization?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task ReadOnlyDemoAdmin_CanSeeTheReport()
    {
        var demoAdmin = await factory.LoginAsDemoAsync("Admin");
        var day = FarDay(6);

        var response = await demoAdmin.GetAsync($"/api/v1/reports/utilization?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ToBeforeFrom_Returns400_WithToErrorKey()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var day = FarDay(7);

        var response = await admin.GetAsync($"/api/v1/reports/utilization?from={day:yyyy-MM-dd}&to={day.AddDays(-1):yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("to", out _));
    }

    [Fact]
    public async Task RangeOver92Days_Returns400_WithToErrorKey()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var day = FarDay(8);

        var response = await admin.GetAsync($"/api/v1/reports/utilization?from={day:yyyy-MM-dd}&to={day.AddDays(92):yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("to", out _));
    }

    [Fact]
    public async Task ExactlyMaxRange_IsAccepted()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var day = FarDay(9);

        var response = await admin.GetAsync($"/api/v1/reports/utilization?from={day:yyyy-MM-dd}&to={day.AddDays(91):yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task MissingDate_Returns400()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var day = FarDay(10);

        var response = await admin.GetAsync($"/api/v1/reports/utilization?to={day:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Cells_CoverOnlyTheWeekdaysInRange_AndEveryOpenHour()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var settings = await GetHallSettingsAsync(admin);
        var openHourCount = (int)Math.Ceiling((settings.CloseTime.ToTimeSpan() - settings.OpenTime.ToTimeSpan()).TotalHours);
        var from = FarDay(11);
        var to = from.AddDays(2); // 3 distinct weekdays

        var report = await admin.GetFromJsonAsync<ReportBody>($"/api/v1/reports/utilization?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");

        var distinctDays = report!.Cells.Select(c => c.DayOfWeek).Distinct().ToList();
        Assert.Equal(3, distinctDays.Count);
        Assert.Equal(3 * openHourCount, report.Cells.Count);
    }
}
