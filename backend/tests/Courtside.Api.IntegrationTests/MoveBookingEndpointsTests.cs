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

/// <summary>docs/api-contracts/move-booking.md, rule by rule.</summary>
[Collection(nameof(ApiTestGroup))]
public sealed class MoveBookingEndpointsTests(CourtsideApiFactory factory)
{
    private const string TooLate = "Too close to the start to move this booking. Ask the hall manager.";

    private sealed record IdBody(Guid Id, string Name);

    private sealed record BookingBody(Guid Id, Guid CourtId, string Area, string Status, decimal Price, decimal PaidAmount, string? Notes, DateTimeOffset StartUtc, DateTimeOffset EndUtc);

    /// <summary>Uses days 100 and later: other tests in the shared database expect the demo coach to have nothing around day 70.</summary>
    private static DateTime At(int daysAhead, int hour) => DateTime.UtcNow.Date.AddDays(daysAhead).AddHours(hour);

    private static string Text(DateTime local) => local.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);

    private static async Task<IdBody> NewCourtAsync(HttpClient admin, bool halves = true)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/courts",
            new { name = $"M-{Guid.NewGuid():N}"[..14], hourlyRate = 100m, peakHourlyRate = 150m, isActive = true, sortOrder = 600, allowsHalfBooking = halves });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<IdBody>())!;
    }

    private static async Task<IdBody> NewTeamAsync(HttpClient coach)
    {
        var response = await coach.PostAsJsonAsync("/api/v1/teams", new { name = $"M {Guid.NewGuid():N}"[..20], color = "#22C55E", isActive = true });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<IdBody>())!;
    }

    private static async Task<BookingBody> BookAsync(HttpClient client, Guid courtId, DateTime start, Guid? teamId = null, string? notes = "n")
    {
        var response = await client.PostAsJsonAsync("/api/v1/bookings",
            new { courtId, teamId, startLocal = Text(start), durationMinutes = 120, notes, createTeamEvent = teamId is not null });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<BookingBody>())!;
    }

    private static Task<HttpResponseMessage> MoveAsync(HttpClient client, Guid id, Guid courtId, DateTime start, int minutes = 120, string? notes = "n", string area = "Full") =>
        client.PatchAsJsonAsync($"/api/v1/bookings/{id}", new { courtId, startLocal = Text(start), durationMinutes = minutes, notes, area });

    private static async Task<BookingBody> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BookingBody>())!;
    }

    private async Task<T> InDbAsync<T>(Func<CourtsideDbContext, Task<T>> work)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<CourtsideDbContext>());
    }

    private Task<int> EditBookingAsync(Guid id, Action<Booking> edit) => InDbAsync(async db =>
    {
        edit(await db.Bookings.SingleAsync(b => b.Id == id));
        return await db.SaveChangesAsync();
    });

    private Task<int> StartInAsync(Guid id, TimeSpan fromNow) => EditBookingAsync(id, b =>
    {
        b.StartUtc = DateTimeOffset.UtcNow.Add(fromNow);
        b.EndUtc = b.StartUtc.AddHours(2);
    });

    private Task<TeamEvent> EventOfAsync(Guid bookingId) =>
        InDbAsync(db => db.TeamEvents.AsNoTracking().Include(e => e.Rsvps).SingleAsync(e => e.BookingId == bookingId));

    /// <summary>A player on the team who answered "going" to the booking's practice.</summary>
    private Task<int> AnswerAsync(Guid teamId, Guid bookingId) => InDbAsync(async db =>
    {
        var now = DateTimeOffset.UtcNow;
        var player = new Player { Id = Guid.CreateVersion7(), FullName = "P", PhoneE164 = "+972500000999", CreatedAt = now, UpdatedAt = now };
        db.Players.Add(player);
        db.TeamMembers.Add(new TeamMember { TeamId = teamId, PlayerId = player.Id, JoinedAt = now });
        var eventId = await db.TeamEvents.Where(e => e.BookingId == bookingId).Select(e => e.Id).SingleAsync();
        db.EventRsvps.Add(new EventRsvp { EventId = eventId, PlayerId = player.Id, Status = RsvpStatus.Going, RespondedAt = now });
        return await db.SaveChangesAsync();
    });

    /// <summary>Runs with changed hall settings and puts the old ones back (the database is shared by all tests).</summary>
    private async Task WithSettingsAsync(Action<HallSettings> change, Func<Task> test)
    {
        var (hours, approval) = await InDbAsync(async db =>
        {
            var s = await db.HallSettings.SingleAsync();
            var old = (s.CancellationHours, s.RequiresApproval);
            change(s);
            await db.SaveChangesAsync();
            return old;
        });
        try
        {
            await test();
        }
        finally
        {
            await InDbAsync(async db =>
            {
                var s = await db.HallSettings.SingleAsync();
                (s.CancellationHours, s.RequiresApproval) = (hours, approval);
                return await db.SaveChangesAsync();
            });
        }
    }

    [Fact]
    public async Task Move_RecalculatesThePrice_AndKeepsPayments()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var court = await NewCourtAsync(admin);
        var booking = await BookAsync(admin, court.Id, At(100, 10));
        (await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/payments", new { amount = 80m, method = "Cash" })).EnsureSuccessStatusCode();

        var moved = await ReadAsync(await MoveAsync(admin, booking.Id, court.Id, At(101, 18), 120, "new notes", "HalfB"));

        Assert.Equal(200m, booking.Price);
        Assert.Equal(150m, moved.Price); // two peak hours at 150, half the court
        Assert.Equal("HalfB", moved.Area);
        Assert.Equal(80m, moved.PaidAmount);
        Assert.Equal("new notes", moved.Notes);
    }

    [Fact]
    public async Task Move_TakesThePracticeAlong_AndAsksThePlayersAgain()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var (court, other, team) = (await NewCourtAsync(admin), await NewCourtAsync(admin), await NewTeamAsync(coach));
        var booking = await BookAsync(coach, court.Id, At(102, 10), team.Id);
        await AnswerAsync(team.Id, booking.Id);

        var moved = await ReadAsync(await MoveAsync(coach, booking.Id, other.Id, At(103, 20)));
        var practice = await EventOfAsync(booking.Id);

        Assert.Equal(moved.StartUtc, practice.StartUtc);
        Assert.Equal(moved.EndUtc, practice.EndUtc);
        Assert.Equal(other.Name, practice.Location);
        Assert.Empty(practice.Rsvps);
    }

    [Fact]
    public async Task ChangingOnlyTheLengthOrCourt_KeepsTheAnswers()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var (court, other, team) = (await NewCourtAsync(admin), await NewCourtAsync(admin), await NewTeamAsync(coach));
        var booking = await BookAsync(coach, court.Id, At(104, 10), team.Id);
        await AnswerAsync(team.Id, booking.Id);

        await ReadAsync(await MoveAsync(coach, booking.Id, other.Id, At(104, 10), 60));
        var practice = await EventOfAsync(booking.Id);

        Assert.Equal(TimeSpan.FromHours(1), practice.EndUtc - practice.StartUtc);
        Assert.Equal(other.Name, practice.Location);
        Assert.Single(practice.Rsvps);
    }

    [Fact]
    public async Task ACancelledPractice_IsLeftAlone()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var (court, team) = (await NewCourtAsync(admin), await NewTeamAsync(coach));
        var booking = await BookAsync(coach, court.Id, At(105, 10), team.Id);
        await AnswerAsync(team.Id, booking.Id);
        var before = await EventOfAsync(booking.Id);
        (await coach.PostAsync(new Uri($"/api/v1/events/{before.Id}/cancel", UriKind.Relative), null)).EnsureSuccessStatusCode();

        await ReadAsync(await MoveAsync(coach, booking.Id, court.Id, At(105, 14)));
        var after = await EventOfAsync(booking.Id);

        Assert.True(after.IsCancelled);
        Assert.Equal(before.StartUtc, after.StartUtc);
        Assert.Single(after.Rsvps);
    }

    [Fact]
    public async Task CloseToTheStart_ACoachCannotMoveAConfirmedBooking_ButAnAdminCan()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        coach.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        var court = await NewCourtAsync(admin);
        var booking = await BookAsync(coach, court.Id, At(106, 10));
        await StartInAsync(booking.Id, TimeSpan.FromHours(3));

        var refused = await MoveAsync(coach, booking.Id, court.Id, At(106, 14));
        coach.DefaultRequestHeaders.AcceptLanguage.Clear();
        coach.DefaultRequestHeaders.AcceptLanguage.ParseAdd("he");
        var refusedInHebrew = await MoveAsync(coach, booking.Id, court.Id, At(106, 14));

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains(TooLate, await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var hebrew = JsonDocument.Parse(await refusedInHebrew.Content.ReadAsStringAsync());
        Assert.Contains(hebrew.RootElement.EnumerateObject(), p => p.Value.ToString().StartsWith("קרוב מדי", StringComparison.Ordinal));
        await ReadAsync(await MoveAsync(admin, booking.Id, court.Id, At(106, 14)));
    }

    [Fact]
    public async Task CloseToTheStart_APendingBookingCanBeMoved_AndNotesCanBeChanged()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var court = await NewCourtAsync(admin);
        var pending = await BookAsync(coach, court.Id, At(107, 10));
        await StartInAsync(pending.Id, TimeSpan.FromHours(3));
        await EditBookingAsync(pending.Id, b => b.Status = BookingStatus.Pending);

        Assert.Equal("Pending", (await ReadAsync(await MoveAsync(coach, pending.Id, court.Id, At(107, 14)))).Status);

        // The stored start is off the slot grid, so this also shows that a notes-only change skips the time checks.
        var confirmed = await BookAsync(coach, court.Id, At(107, 18));
        await StartInAsync(confirmed.Id, TimeSpan.FromHours(3));
        var stored = await InDbAsync(db => db.Bookings.AsNoTracking().SingleAsync(b => b.Id == confirmed.Id));
        var local = TimeZoneInfo.ConvertTime(stored.StartUtc, TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem")).DateTime;
        var notesOnly = await coach.PatchAsJsonAsync($"/api/v1/bookings/{confirmed.Id}",
            new { courtId = court.Id, startLocal = local.ToString("O", CultureInfo.InvariantCulture), durationMinutes = 120, notes = "bring balls", area = "Full" });
        Assert.Equal("bring balls", (await ReadAsync(notesOnly)).Notes);
    }

    [Fact]
    public async Task TheLimitIsTheHallsOwnCancellationHours()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var court = await NewCourtAsync(admin);
        var booking = await BookAsync(coach, court.Id, At(108, 10));
        await StartInAsync(booking.Id, TimeSpan.FromHours(30));

        await WithSettingsAsync(s => s.CancellationHours = 48, async () =>
            Assert.Equal(HttpStatusCode.Conflict, (await MoveAsync(coach, booking.Id, court.Id, At(108, 14))).StatusCode));
        await WithSettingsAsync(s => s.CancellationHours = 24, async () =>
            Assert.Equal(HttpStatusCode.OK, (await MoveAsync(coach, booking.Id, court.Id, At(108, 14))).StatusCode));
    }

    [Fact]
    public async Task WithApproval_AMovedBookingGoesBackToPending_ButNotForNotesOrAnAdmin()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var court = await NewCourtAsync(admin);
        var booking = await BookAsync(coach, court.Id, At(109, 10));

        await WithSettingsAsync(s => s.RequiresApproval = true, async () =>
        {
            Assert.Equal("Confirmed", (await ReadAsync(await MoveAsync(coach, booking.Id, court.Id, At(109, 10), notes: "only notes"))).Status);
            Assert.Equal("Confirmed", (await ReadAsync(await MoveAsync(admin, booking.Id, court.Id, At(109, 12)))).Status);
            Assert.Equal("Pending", (await ReadAsync(await MoveAsync(coach, booking.Id, court.Id, At(109, 12), 60))).Status);
        });
        // Without the setting, moving a pending booking does not approve it.
        Assert.Equal("Pending", (await ReadAsync(await MoveAsync(coach, booking.Id, court.Id, At(109, 15)))).Status);
    }

    [Fact]
    public async Task ATakenSlot_Returns409WithAlternatives_AndMovesNothing()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var (court, team) = (await NewCourtAsync(admin), await NewTeamAsync(coach));
        var booking = await BookAsync(coach, court.Id, At(111, 10), team.Id);
        await BookAsync(admin, court.Id, At(111, 14));

        var response = await MoveAsync(coach, booking.Id, court.Id, At(111, 15));
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.True(problem.RootElement.GetProperty("alternatives").GetArrayLength() > 0);
        Assert.Equal(booking.StartUtc, (await EventOfAsync(booking.Id)).StartUtc);
        // Its own old time does not count as taken.
        await ReadAsync(await MoveAsync(coach, booking.Id, court.Id, At(111, 11)));
    }

    [Fact]
    public async Task BadInput_Returns400_AndEndedStates409()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var small = await NewCourtAsync(admin, halves: false);
        var booking = await BookAsync(admin, small.Id, At(112, 10));

        Assert.Equal(HttpStatusCode.BadRequest, (await MoveAsync(admin, booking.Id, small.Id, At(112, 5))).StatusCode); // closed
        Assert.Equal(HttpStatusCode.BadRequest, (await MoveAsync(admin, booking.Id, small.Id, At(112, 10).AddMinutes(10))).StatusCode); // off the grid
        Assert.Equal(HttpStatusCode.BadRequest, (await MoveAsync(admin, booking.Id, small.Id, At(-1, 10))).StatusCode); // past
        Assert.Equal(HttpStatusCode.BadRequest, (await MoveAsync(admin, booking.Id, small.Id, At(112, 12), area: "HalfA")).StatusCode);

        await StartInAsync(booking.Id, TimeSpan.FromMinutes(-10));
        Assert.Equal(HttpStatusCode.Conflict, (await MoveAsync(admin, booking.Id, small.Id, At(112, 12))).StatusCode);
        await EditBookingAsync(booking.Id, b => b.Status = BookingStatus.Cancelled);
        Assert.Equal(HttpStatusCode.Conflict, (await MoveAsync(admin, booking.Id, small.Id, At(112, 12))).StatusCode);
    }

    [Fact]
    public async Task OnlyThoseWhoManageTheBooking_CanMoveIt()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var otherCoach = await factory.NewCoachAsync();
        var court = await NewCourtAsync(admin);
        var booking = await BookAsync(admin, court.Id, At(113, 10));

        Assert.Equal(HttpStatusCode.NotFound, (await MoveAsync(otherCoach, booking.Id, court.Id, At(113, 12))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await MoveAsync(admin, Guid.NewGuid(), court.Id, At(113, 12))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await MoveAsync(await factory.LoginAsAsync("Player"), booking.Id, court.Id, At(113, 12))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await MoveAsync(factory.CreateClient(), booking.Id, court.Id, At(113, 12))).StatusCode);
    }
}
