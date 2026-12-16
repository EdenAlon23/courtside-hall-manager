using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Courtside.Api.IntegrationTests;

/// <summary>Half-court bookings: the two halves can be rented side by side, a full court blocks both.</summary>
[Collection(nameof(ApiTestGroup))]
public sealed class HalfCourtEndpointsTests(CourtsideApiFactory factory)
{
    private sealed record CourtBody(Guid Id, string Name, bool AllowsHalfBooking);

    private sealed record BookingBody(Guid Id, string Area, decimal Price);

    private sealed record SlotBody(DateTime StartLocal, bool IsAvailable, bool HalfAAvailable, bool HalfBAvailable);

    private sealed record CourtAvailabilityBody(Guid CourtId, bool AllowsHalfBooking, List<SlotBody> Slots);

    private sealed record AvailabilityBody(List<CourtAvailabilityBody> Courts);

    private static DateOnly FutureDay(int daysAhead) => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(daysAhead));

    private static async Task<Guid> NewCourtAsync(HttpClient admin, bool allowsHalf = true)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/courts",
            new { name = $"H-{Guid.NewGuid():N}"[..14], hourlyRate = 100m, isActive = true, sortOrder = 600, allowsHalfBooking = allowsHalf });
        response.EnsureSuccessStatusCode();
        var court = (await response.Content.ReadFromJsonAsync<CourtBody>())!;
        Assert.Equal(allowsHalf, court.AllowsHalfBooking);
        return court.Id;
    }

    private static object Booking(Guid courtId, DateOnly day, int hour, string area, int minutes = 60) =>
        new { courtId, startLocal = day.ToDateTime(new TimeOnly(hour, 0)).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture), durationMinutes = minutes, area };

    [Fact]
    public async Task TwoHalves_CanBeBookedAtTheSameTime_ForHalfThePrice()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var day = FutureDay(50);

        var halfA = await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10, "HalfA"));
        var halfB = await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10, "HalfB"));

        Assert.Equal(HttpStatusCode.Created, halfA.StatusCode);
        Assert.Equal(HttpStatusCode.Created, halfB.StatusCode);
        var booking = (await halfA.Content.ReadFromJsonAsync<BookingBody>())!;
        Assert.Equal("HalfA", booking.Area);
        Assert.Equal(50m, booking.Price);
    }

    [Fact]
    public async Task FullCourt_ClashesWithAHalf_AndTheOtherHalfIsOffered()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var day = FutureDay(51);
        (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10, "HalfA"))).EnsureSuccessStatusCode();

        var full = await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10, "Full"));
        var sameHalf = await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10, "HalfA"));

        Assert.Equal(HttpStatusCode.Conflict, full.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, sameHalf.StatusCode);
        using var problem = JsonDocument.Parse(await sameHalf.Content.ReadAsStringAsync());
        var first = problem.RootElement.GetProperty("alternatives")[0];
        Assert.Equal(courtId, first.GetProperty("courtId").GetGuid());
        Assert.Equal("HalfB", first.GetProperty("area").GetString());
    }

    [Fact]
    public async Task CourtThatCannotBeSplit_RejectsAHalf()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin, allowsHalf: false);

        var response = await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, FutureDay(52), 10, "HalfB"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"area\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Availability_ReportsEachHalf()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var day = FutureDay(53);
        (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10, "HalfB"))).EnsureSuccessStatusCode();

        var availability = await factory.CreateClient().GetFromJsonAsync<AvailabilityBody>(
            new Uri($"/api/v1/availability?date={day:yyyy-MM-dd}&courtId={courtId}", UriKind.Relative));

        var court = Assert.Single(availability!.Courts);
        Assert.True(court.AllowsHalfBooking);
        var slot = court.Slots.First(s => s.StartLocal.Hour == 10);
        Assert.False(slot.IsAvailable);
        Assert.True(slot.HalfAAvailable);
        Assert.False(slot.HalfBAvailable);
    }

    [Fact]
    public async Task ExclusionConstraint_AllowsBothHalves_ButNotFullOverAHalf()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var userId = await db.Users.Where(u => u.Role == UserRole.Admin).Select(u => u.Id).FirstAsync();
        var start = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(54).AddHours(8), TimeSpan.Zero);

        Booking Row(CourtArea area) => new()
        {
            Id = Guid.CreateVersion7(),
            CourtId = courtId,
            Area = area,
            BookedByUserId = userId,
            StartUtc = start,
            EndUtc = start.AddHours(1),
            Status = BookingStatus.Confirmed,
            Price = 1m,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        db.Bookings.Add(Row(CourtArea.HalfA));
        db.Bookings.Add(Row(CourtArea.HalfB));
        await db.SaveChangesAsync();

        db.Bookings.Add(Row(CourtArea.Full));
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ExclusionViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }
}
