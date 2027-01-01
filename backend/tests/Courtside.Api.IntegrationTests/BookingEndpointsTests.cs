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

[Collection(nameof(ApiTestGroup))]
public sealed class BookingEndpointsTests(CourtsideApiFactory factory)
{
    private sealed record CourtBody(Guid Id, string Name);

    private sealed record TeamBody(Guid Id, string Name, Guid CoachUserId);

    private sealed record BookingBody(Guid Id, Guid CourtId, Guid? TeamId, string Status, decimal Price, decimal PaidAmount, bool IsLateCancellation, DateTimeOffset StartUtc, DateTimeOffset EndUtc, DateTime StartLocal, bool CanEdit);

    private sealed record SlotBody(DateTime StartLocal, bool IsAvailable);

    private sealed record CourtAvailabilityBody(Guid CourtId, List<SlotBody> Slots);

    private sealed record AvailabilityBody(List<CourtAvailabilityBody> Courts);

    private sealed record OccurrenceBody(DateOnly Date, string State);

    private sealed record SeriesBody(Guid? SeriesId, bool DryRun, List<OccurrenceBody> Occurrences, List<BookingBody> Created);

    private sealed record OutstandingRow(Guid BookingId, decimal Outstanding);

    private sealed record OutstandingBody(List<OutstandingRow> Rows, decimal TotalOutstanding);

    /// <summary>A hall-local date far enough ahead to be bookable and away from the seeded demo bookings.</summary>
    private static DateOnly FutureDay(int daysAhead = 40) => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(daysAhead));

    /// <summary>Each test gets its own court, so tests sharing one database never collide on slots.</summary>
    private static async Task<Guid> NewCourtAsync(HttpClient admin, decimal rate = 100m, decimal? peak = null)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/courts",
            new { name = $"T-{Guid.NewGuid():N}"[..14], hourlyRate = rate, peakHourlyRate = peak, isActive = true, sortOrder = 500 });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CourtBody>())!.Id;
    }

    private static object Booking(Guid courtId, DateOnly day, int hour, int minutes = 120, Guid? teamId = null) =>
        new { courtId, teamId, startLocal = day.ToDateTime(new TimeOnly(hour, 0)).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture), durationMinutes = minutes, notes = "test" };

    [Fact]
    public async Task Coach_CreatesBooking_ForOwnTeam_WithServerComputedPrice()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var courtId = await NewCourtAsync(admin, rate: 150m, peak: 200m);
        var team = (await coach.GetFromJsonAsync<List<TeamBody>>(new Uri("/api/v1/teams", UriKind.Relative)))!.First();

        var response = await coach.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, FutureDay(), 16, 120, team.Id));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = await response.Content.ReadFromJsonAsync<BookingBody>();
        Assert.Equal("Confirmed", booking!.Status);
        Assert.Equal(350m, booking.Price); // 16-17 regular (150) + 17-18 peak (200)
        Assert.Equal(team.Id, booking.TeamId);
        Assert.Equal(TimeSpan.FromHours(2), booking.EndUtc - booking.StartUtc);
        Assert.True(booking.CanEdit);
    }

    [Fact]
    public async Task CreateBooking_WithoutSigningIn_IsRejected()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/bookings", Booking(Guid.NewGuid(), FutureDay(), 10));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task OverlappingBooking_Returns409_WithAlternatives_AndBackToBackIsAllowed()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var day = FutureDay(41);
        (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10))).EnsureSuccessStatusCode();

        var overlap = await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 11));
        var backToBack = await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 12));

        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        using var problem = JsonDocument.Parse(await overlap.Content.ReadAsStringAsync());
        Assert.EndsWith("/booking-conflict", problem.RootElement.GetProperty("type").GetString(), StringComparison.Ordinal);
        Assert.Equal(1, problem.RootElement.GetProperty("conflicts").GetArrayLength());
        Assert.True(problem.RootElement.GetProperty("alternatives").GetArrayLength() > 0);
        Assert.Equal(HttpStatusCode.Created, backToBack.StatusCode);
    }

    [Fact]
    public async Task ConcurrentRequestsForTheSameSlot_ExactlyOneSucceeds_OthersGet409()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var request = Booking(courtId, FutureDay(42), 18);

        var responses = await Task.WhenAll(Enumerable.Range(0, 24).Select(_ => admin.PostAsJsonAsync("/api/v1/bookings", request)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(23, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task ExclusionConstraint_RejectsOverlapWrittenDirectlyToTheDatabase()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var userId = await db.Users.Where(u => u.Role == UserRole.Admin).Select(u => u.Id).FirstAsync();
        var start = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(43).AddHours(8), TimeSpan.Zero);

        Booking Row(DateTimeOffset s, BookingStatus status) => new()
        {
            Id = Guid.CreateVersion7(),
            CourtId = courtId,
            BookedByUserId = userId,
            StartUtc = s,
            EndUtc = s.AddHours(2),
            Status = status,
            Price = 1m,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        db.Bookings.Add(Row(start, BookingStatus.Confirmed));
        db.Bookings.Add(Row(start.AddHours(1), BookingStatus.Cancelled)); // cancelled rows are ignored by the constraint
        await db.SaveChangesAsync();

        db.Bookings.Add(Row(start.AddHours(1), BookingStatus.Confirmed));
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ExclusionViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Theory]
    [InlineData(6, 120)]   // before opening hours
    [InlineData(22, 120)]  // ends after closing
    [InlineData(10, 45)]   // shorter than minimum and off-grid
    public async Task InvalidTimes_Return400(int hour, int minutes)
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);

        var response = await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, FutureDay(), hour, minutes));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PastBooking_Returns400()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);

        var response = await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, FutureDay(-2), 10));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Coach_CannotSeeOrCancelSomeoneElsesBooking()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var courtId = await NewCourtAsync(admin);
        var created = await (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, FutureDay(44), 10))).Content.ReadFromJsonAsync<BookingBody>();

        var get = await coach.GetAsync(new Uri($"/api/v1/bookings/{created!.Id}", UriKind.Relative));
        var cancel = await coach.PostAsJsonAsync($"/api/v1/bookings/{created.Id}/cancel", new { reason = "x" });

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, cancel.StatusCode);
    }

    [Fact]
    public async Task Cancel_FreesTheSlot_AndEarlyCancelIsNotLate()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var day = FutureDay(45);
        var created = await (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10))).Content.ReadFromJsonAsync<BookingBody>();

        var cancel = await admin.PostAsJsonAsync($"/api/v1/bookings/{created!.Id}/cancel", new { reason = "rain" });
        var cancelled = await cancel.Content.ReadFromJsonAsync<BookingBody>();
        var again = await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10));

        Assert.Equal("Cancelled", cancelled!.Status);
        Assert.False(cancelled.IsLateCancellation);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    /// <summary>Changes a stored booking directly, for states the API cannot reach on demand (already started, starting soon).</summary>
    private async Task EditStoredBookingAsync(Guid id, Action<Booking> edit)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        edit(await db.Bookings.SingleAsync(b => b.Id == id));
        await db.SaveChangesAsync();
    }

    private static void StartIn(Booking booking, TimeSpan fromNow)
    {
        booking.StartUtc = DateTimeOffset.UtcNow.Add(fromNow);
        booking.EndUtc = booking.StartUtc.AddHours(2);
    }

    [Fact]
    public async Task LateCancellation_StaysChargeable_AndShowsInTheOutstandingReport()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin, rate: 100m);
        var booking = await (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, FutureDay(51), 10))).Content.ReadFromJsonAsync<BookingBody>();
        await EditStoredBookingAsync(booking!.Id, b => StartIn(b, TimeSpan.FromHours(3)));

        var cancelled = await (await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/cancel", new { reason = "late" })).Content.ReadFromJsonAsync<BookingBody>();
        var report = await admin.GetFromJsonAsync<OutstandingBody>(new Uri("/api/v1/reports/outstanding-payments", UriKind.Relative));
        var payment = await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/payments", new { amount = 50m, method = "Cash" });

        Assert.True(cancelled!.IsLateCancellation);
        Assert.Equal(200m, report!.Rows.Single(r => r.BookingId == booking.Id).Outstanding);
        Assert.Equal(HttpStatusCode.Created, payment.StatusCode);
    }

    [Fact]
    public async Task EarlyCancellation_TakesNoPayment_AndCannotBeCancelledAgain()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var booking = await (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, FutureDay(52), 10))).Content.ReadFromJsonAsync<BookingBody>();
        (await admin.PostAsJsonAsync($"/api/v1/bookings/{booking!.Id}/cancel", new { reason = "rain" })).EnsureSuccessStatusCode();

        var payment = await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/payments", new { amount = 50m, method = "Cash" });
        var again = await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/cancel", new { reason = "again" });

        Assert.Equal(HttpStatusCode.Conflict, payment.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task StartedBooking_CanOnlyBeCancelledByAnAdmin()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var courtId = await NewCourtAsync(admin);
        var booking = await (await coach.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, FutureDay(53), 10))).Content.ReadFromJsonAsync<BookingBody>();
        await EditStoredBookingAsync(booking!.Id, b => StartIn(b, TimeSpan.FromMinutes(-30)));

        var byCoach = await coach.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/cancel", new { reason = "x" });
        var byAdmin = await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/cancel", new { reason = "x" });

        Assert.Equal(HttpStatusCode.Conflict, byCoach.StatusCode);
        Assert.Equal(HttpStatusCode.OK, byAdmin.StatusCode);
    }

    [Fact]
    public async Task PendingBooking_TakesNoPayment_UntilApproved()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var booking = await (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, FutureDay(54), 10))).Content.ReadFromJsonAsync<BookingBody>();
        await EditStoredBookingAsync(booking!.Id, b => b.Status = BookingStatus.Pending);

        var early = await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/payments", new { amount = 50m, method = "Cash" });
        (await admin.PostAsync(new Uri($"/api/v1/bookings/{booking.Id}/approve", UriKind.Relative), null)).EnsureSuccessStatusCode();
        var approved = await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/payments", new { amount = 50m, method = "Cash" });

        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal(HttpStatusCode.Created, approved.StatusCode);
    }

    [Fact]
    public async Task Move_RecalculatesPrice_AndRejectsOverlap()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin, rate: 100m, peak: 150m);
        var day = FutureDay(46);
        var first = await (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10))).Content.ReadFromJsonAsync<BookingBody>();
        (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 14))).EnsureSuccessStatusCode();

        var moved = await admin.PatchAsJsonAsync($"/api/v1/bookings/{first!.Id}",
            new { courtId, startLocal = day.ToDateTime(new TimeOnly(18, 0)).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture), durationMinutes = 60 });
        var clash = await admin.PatchAsJsonAsync($"/api/v1/bookings/{first.Id}",
            new { courtId, startLocal = day.ToDateTime(new TimeOnly(14, 30)).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture), durationMinutes = 60 });

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(150m, (await moved.Content.ReadFromJsonAsync<BookingBody>())!.Price);
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
    }

    [Fact]
    public async Task Availability_IsPublic_AndMarksBookedSlots()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var day = FutureDay(47);
        (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, day, 10, 60))).EnsureSuccessStatusCode();

        var availability = await factory.CreateClient().GetFromJsonAsync<AvailabilityBody>(
            new Uri($"/api/v1/availability?date={day:yyyy-MM-dd}&courtId={courtId}", UriKind.Relative));

        var slots = availability!.Courts.Single().Slots;
        Assert.False(slots.Single(s => s.StartLocal.Hour == 10 && s.StartLocal.Minute == 0).IsAvailable);
        Assert.False(slots.Single(s => s.StartLocal.Hour == 10 && s.StartLocal.Minute == 30).IsAvailable);
        Assert.True(slots.Single(s => s.StartLocal.Hour == 11 && s.StartLocal.Minute == 0).IsAvailable);
    }

    [Fact]
    public async Task Series_DryRunShowsConflicts_ThenCreatesOnlyFreeDates()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var from = FutureDay(50);
        var to = from.AddDays(27); // exactly 4 weeks -> 4 occurrences
        (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, from.AddDays(7), 19))).EnsureSuccessStatusCode();
        var series = new { courtId, dayOfWeek = from.DayOfWeek.ToString(), startTime = "19:00", durationMinutes = 120, fromDate = from, toDate = to };

        var dry = await (await admin.PostAsJsonAsync("/api/v1/bookings/series?dryRun=true", series)).Content.ReadFromJsonAsync<SeriesBody>();
        var real = await admin.PostAsJsonAsync("/api/v1/bookings/series", series);

        Assert.True(dry!.DryRun);
        Assert.Equal(4, dry.Occurrences.Count);
        Assert.Equal(1, dry.Occurrences.Count(o => o.State == "Conflict"));
        Assert.Empty(dry.Created);
        var created = await real.Content.ReadFromJsonAsync<SeriesBody>();
        Assert.NotNull(created!.SeriesId);
        Assert.Equal(3, created.Created.Count);
    }

    /// <summary>A series follows the same "at most a year ahead" rule as a single booking, up to its last date.</summary>
    [Theory]
    [InlineData(800, 821, "fromDate")]
    [InlineData(350, 378, "toDate")] // starts inside the year, ends after it
    public async Task Series_BeyondTheBookingHorizon_Returns400_AndSavesNothing(int fromDays, int toDays, string key)
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        var (from, to) = (FutureDay(fromDays), FutureDay(toDays));
        var series = new { courtId, dayOfWeek = from.DayOfWeek.ToString(), startTime = "19:00", durationMinutes = 120, fromDate = from, toDate = to };

        foreach (var url in new[] { "/api/v1/bookings/series?dryRun=true", "/api/v1/bookings/series" })
        {
            var response = await admin.PostAsJsonAsync(url, series);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(key, out _));
        }
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<CourtsideDbContext>().Bookings.AnyAsync(b => b.CourtId == courtId));
    }

    [Fact]
    public async Task Payments_AdminOnly_CannotOverpay_AndClearOutstandingBalance()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var courtId = await NewCourtAsync(admin, rate: 100m);
        var booking = await (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, FutureDay(48), 10))).Content.ReadFromJsonAsync<BookingBody>();

        var byCoach = await coach.PostAsJsonAsync($"/api/v1/bookings/{booking!.Id}/payments", new { amount = 50m, method = "Cash" });
        var overpay = await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/payments", new { amount = 250m, method = "Cash" });
        var partial = await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/payments", new { amount = 150m, method = "Bit", reference = "B-1" });
        var report = await admin.GetFromJsonAsync<OutstandingBody>(new Uri("/api/v1/reports/outstanding-payments", UriKind.Relative));
        var rest = await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/payments", new { amount = 50m, method = "Cash" });
        var after = await admin.GetFromJsonAsync<OutstandingBody>(new Uri("/api/v1/reports/outstanding-payments", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, byCoach.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, overpay.StatusCode);
        Assert.Equal(HttpStatusCode.Created, partial.StatusCode);
        Assert.Equal(50m, report!.Rows.Single(r => r.BookingId == booking.Id).Outstanding);
        Assert.Equal(HttpStatusCode.Created, rest.StatusCode);
        Assert.DoesNotContain(after!.Rows, r => r.BookingId == booking.Id);
    }

    [Fact]
    public async Task Reports_AreAdminOnly()
    {
        var coach = await factory.LoginAsAsync("Coach");

        var response = await coach.GetAsync(new Uri("/api/v1/reports/outstanding-payments", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CourtWithBookings_CannotBeDeleted()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var courtId = await NewCourtAsync(admin);
        (await admin.PostAsJsonAsync("/api/v1/bookings", Booking(courtId, FutureDay(49), 10))).EnsureSuccessStatusCode();

        var response = await admin.DeleteAsync(new Uri($"/api/v1/courts/{courtId}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task SeededDemo_HasTeamsAndBookingsForTheCoach()
    {
        var coach = await factory.LoginAsAsync("Coach");

        var teams = await coach.GetFromJsonAsync<List<TeamBody>>(new Uri("/api/v1/teams", UriKind.Relative));
        var bookings = await coach.GetFromJsonAsync<List<BookingBody>>(new Uri("/api/v1/bookings", UriKind.Relative));

        // Other tests in the shared database create more teams for this coach, so assert on the seeded ones.
        Assert.Contains(teams!, t => t.Name == "הפועל נוער (דמו)");
        Assert.Contains(teams!, t => t.Name == "מכבי בוגרים (דמו)");
        Assert.NotEmpty(bookings!);
    }
}
