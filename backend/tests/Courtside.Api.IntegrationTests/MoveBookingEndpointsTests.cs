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

    private sealed record BookingBody(Guid Id, Guid CourtId, string Area, string Status, decimal Price, decimal PaidAmount, string? Notes, DateTimeOffset StartUtc, DateTimeOffset EndUtc, uint Version = 0);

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

    private const string PlayerPassword = "Another!Player2026";

    /// <summary>A signed-in player on the team, who can answer through the API.</summary>
    private async Task<HttpClient> NewPlayerLoginAsync(Guid teamId)
    {
        var email = $"player-{Guid.NewGuid():N}@courtside.test";
        (await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register", new { fullName = "P", email, password = PlayerPassword, acceptedPrivacyPolicy = true })).EnsureSuccessStatusCode();
        await InDbAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
            var player = new Player { Id = Guid.CreateVersion7(), FullName = "P", PhoneE164 = "+972500000997", UserId = userId, CreatedAt = now, UpdatedAt = now };
            db.AddRange(player, new TeamMember { TeamId = teamId, PlayerId = player.Id, JoinedAt = now });
            return await db.SaveChangesAsync();
        });
        return await StaffHelpers.LoginAsync(factory.CreateClient(), email, PlayerPassword);
    }

    private static Task<HttpResponseMessage> RsvpAsync(HttpClient player, Guid eventId, DateTimeOffset? startUtc) =>
        player.PutAsJsonAsync($"/api/v1/events/{eventId}/rsvp", new { status = "Going", startUtc });

    private static async Task AssertConflictAsync(HttpResponseMessage response, string text)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(text, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private static HttpClient InEnglish(HttpClient client)
    {
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        return client;
    }

    private Task<int> EditPracticeAsync(Guid bookingId, int startMinutes, int endMinutes) => InDbAsync(async db =>
    {
        var practice = await db.TeamEvents.SingleAsync(e => e.BookingId == bookingId);
        practice.StartUtc = practice.StartUtc.AddMinutes(startMinutes);
        practice.EndUtc = practice.EndUtc.AddMinutes(endMinutes);
        practice.Location = "side entrance";
        return await db.SaveChangesAsync();
    });

    [Fact]
    public async Task APracticeTheCoachEdited_KeepsItsTimeAndAnswers_WhenOnlyTheLengthOrCourtChanges()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var (court, other, team) = (await NewCourtAsync(admin), await NewCourtAsync(admin), await NewTeamAsync(coach));
        var booking = await BookAsync(coach, court.Id, At(120, 10), team.Id);
        await AnswerAsync(team.Id, booking.Id);
        await EditPracticeAsync(booking.Id, 15, -45); // 10:15-11:15 inside 10:00-12:00
        var edited = await EventOfAsync(booking.Id);

        await ReadAsync(await MoveAsync(coach, booking.Id, court.Id, At(120, 10), 90));
        var afterLength = await EventOfAsync(booking.Id);
        await ReadAsync(await MoveAsync(coach, booking.Id, other.Id, At(120, 10), 90));
        var afterCourt = await EventOfAsync(booking.Id);

        Assert.Equal((edited.StartUtc, edited.EndUtc, "side entrance"), (afterLength.StartUtc, afterLength.EndUtc, afterLength.Location));
        Assert.Equal((edited.StartUtc, edited.EndUtc, other.Name), (afterCourt.StartUtc, afterCourt.EndUtc, afterCourt.Location));
        Assert.Single(afterCourt.Rsvps);
    }

    [Fact]
    public async Task APracticeTheCoachEdited_ShiftsWithTheBooking_OrFallsBackToItsTimes()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var (court, team) = (await NewCourtAsync(admin), await NewTeamAsync(coach));
        var booking = await BookAsync(coach, court.Id, At(121, 10), team.Id);
        await AnswerAsync(team.Id, booking.Id);
        await EditPracticeAsync(booking.Id, 30, 0); // 10:30-12:00

        var moved = await ReadAsync(await MoveAsync(coach, booking.Id, court.Id, At(122, 14)));
        var shifted = await EventOfAsync(booking.Id);
        var shorter = await ReadAsync(await MoveAsync(coach, booking.Id, court.Id, At(122, 14), 60)); // 14:30-16:00 no longer fits
        var reset = await EventOfAsync(booking.Id);

        Assert.Equal((moved.StartUtc.AddMinutes(30), moved.EndUtc), (shifted.StartUtc, shifted.EndUtc));
        Assert.Empty(shifted.Rsvps);
        Assert.Equal((shorter.StartUtc, shorter.EndUtc), (reset.StartUtc, reset.EndUtc));
    }

    [Fact]
    public async Task AnAnswerForAnotherTime_Returns409()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var (court, team) = (await NewCourtAsync(admin), await NewTeamAsync(coach));
        var booking = await BookAsync(coach, court.Id, At(123, 10), team.Id);
        var player = InEnglish(await NewPlayerLoginAsync(team.Id));
        var practice = await EventOfAsync(booking.Id);

        Assert.Equal(HttpStatusCode.OK, (await RsvpAsync(player, practice.Id, practice.StartUtc)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RsvpAsync(player, practice.Id, practice.StartUtc.ToOffset(TimeSpan.FromHours(2)))).StatusCode);
        var moved = await ReadAsync(await MoveAsync(coach, booking.Id, court.Id, At(124, 10)));

        await AssertConflictAsync(await RsvpAsync(player, practice.Id, practice.StartUtc), "The time of this event has changed. Check the new time and answer again.");
        Assert.Empty((await EventOfAsync(booking.Id)).Rsvps);
        Assert.Equal(HttpStatusCode.OK, (await RsvpAsync(player, practice.Id, moved.StartUtc)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RsvpAsync(player, practice.Id, null)).StatusCode); // optional
    }

    [Fact]
    public async Task AnsweringDuringAMove_NeverLeavesAnAnswerForTheOldTime()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var (court, other, team) = (await NewCourtAsync(admin), await NewCourtAsync(admin), await NewTeamAsync(coach));
        var booking = await BookAsync(coach, court.Id, At(125, 8), team.Id);
        var players = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => NewPlayerLoginAsync(team.Id)));

        for (var round = 1; round <= 6; round++)
        {
            var practice = await EventOfAsync(booking.Id);
            var move = MoveAsync(coach, booking.Id, round % 2 == 0 ? court.Id : other.Id, At(125 + round, 8));
            var answers = await Task.WhenAll(players.Select(p => RsvpAsync(p, practice.Id, practice.StartUtc)));

            Assert.Equal(HttpStatusCode.OK, (await move).StatusCode);
            Assert.All(answers, a => Assert.Contains(a.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
            var after = await EventOfAsync(booking.Id);
            Assert.NotEqual(practice.StartUtc, after.StartUtc);
            Assert.Empty(after.Rsvps);
        }
    }

    [Fact]
    public async Task ManyMovesToTheSameSlot_OneWins_AndTheOthersKeepTheirPractice()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var (target, first, second, team) = (await NewCourtAsync(admin), await NewCourtAsync(admin), await NewCourtAsync(admin), await NewTeamAsync(coach));
        var bookings = new List<BookingBody>();
        for (var i = 0; i < 8; i++)
        {
            bookings.Add(await BookAsync(coach, i % 2 == 0 ? first.Id : second.Id, At(140 + i, 10), team.Id));
            await AnswerAsync(team.Id, bookings[i].Id);
        }

        var responses = await Task.WhenAll(bookings.Select(b => MoveAsync(coach, b.Id, target.Id, At(150, 18))));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        foreach (var (booking, response) in bookings.Zip(responses))
        {
            var practice = await EventOfAsync(booking.Id);
            var stored = await InDbAsync(db => db.Bookings.AsNoTracking().SingleAsync(b => b.Id == booking.Id));
            var won = response.StatusCode == HttpStatusCode.OK;
            Assert.Equal(won ? target.Id : booking.CourtId, stored.CourtId);
            Assert.Equal((stored.StartUtc, stored.EndUtc), (practice.StartUtc, practice.EndUtc));
            Assert.Equal(won, practice.StartUtc != booking.StartUtc);
            Assert.Equal(won ? 0 : 1, practice.Rsvps.Count);
        }
    }

    [Fact]
    public async Task Approve_WithAnOldVersion_Returns409_AndEveryAnswerCarriesTheCurrentVersion()
    {
        var admin = InEnglish(await factory.LoginAsAsync("Admin"));
        var coach = await factory.LoginAsAsync("Coach");
        var court = await NewCourtAsync(admin);
        async Task<uint> StoredVersionAsync(Guid id) => await InDbAsync(db => db.Bookings.Where(b => b.Id == id).Select(b => b.Version).SingleAsync());
        Task<HttpResponseMessage> ApproveAsync(Guid id, string query) => admin.PostAsync(new Uri($"/api/v1/bookings/{id}/approve{query}", UriKind.Relative), null);

        await WithSettingsAsync(s => s.RequiresApproval = true, async () =>
        {
            var seen = await BookAsync(coach, court.Id, At(151, 10));
            Assert.NotEqual(0u, seen.Version);
            Assert.Equal(await StoredVersionAsync(seen.Id), seen.Version);
            var moved = await ReadAsync(await MoveAsync(coach, seen.Id, court.Id, At(151, 14)));
            Assert.Equal(await StoredVersionAsync(seen.Id), moved.Version);
            Assert.NotEqual(seen.Version, moved.Version);
            var noted = await ReadAsync(await MoveAsync(coach, seen.Id, court.Id, At(151, 14), notes: "balls"));
            Assert.Equal(await StoredVersionAsync(seen.Id), noted.Version);

            await AssertConflictAsync(await ApproveAsync(seen.Id, $"?version={seen.Version}"), "This booking changed since you opened it. Check it again.");
            var approved = await ReadAsync(await ApproveAsync(seen.Id, $"?version={noted.Version}"));
            Assert.Equal("Confirmed", approved.Status);
            Assert.Equal(await StoredVersionAsync(seen.Id), approved.Version);

            var withoutVersion = await BookAsync(coach, court.Id, At(152, 10));
            Assert.Equal("Confirmed", (await ReadAsync(await ApproveAsync(withoutVersion.Id, string.Empty))).Status);
        });
    }

    [Fact]
    public async Task Reject_WithPayments_Returns409_ButTheBookingCanStillBeCancelled()
    {
        var admin = InEnglish(await factory.LoginAsAsync("Admin"));
        var court = await NewCourtAsync(admin);
        var booking = await BookAsync(admin, court.Id, At(153, 10));
        (await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/payments", new { amount = 50m, method = "Cash" })).EnsureSuccessStatusCode();
        await EditBookingAsync(booking.Id, b => b.Status = BookingStatus.Pending);

        await AssertConflictAsync(await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/reject", new { reason = "x" }), "This booking has payments. Approve it, or move it to another time.");
        Assert.Equal("Cancelled", (await ReadAsync(await admin.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/cancel", new { reason = "x" }))).Status);
    }

    [Fact]
    public async Task WhenTheTeamGetsAnotherCoach_ItsBookingsGoToTheNewOne()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var oldCoach = await factory.NewCoachAsync();
        var (email, password) = await factory.NewCoachCredentialsAsync();
        var newCoach = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        var (court, team) = (await NewCourtAsync(admin), await NewTeamAsync(oldCoach));
        var ofTeam = await BookAsync(oldCoach, court.Id, At(154, 10), team.Id);
        var own = await BookAsync(oldCoach, court.Id, At(154, 14));
        await InDbAsync(async db =>
        {
            (await db.Teams.SingleAsync(t => t.Id == team.Id)).CoachUserId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
            return await db.SaveChangesAsync();
        });
        var range = new Uri($"/api/v1/bookings?from={At(154, 0):yyyy-MM-dd}T00:00:00Z&to={At(155, 0):yyyy-MM-dd}T00:00:00Z", UriKind.Relative);
        async Task<List<Guid>> ListAsync(HttpClient client) => (await client.GetFromJsonAsync<List<BookingBody>>(range))!.ConvertAll(b => b.Id);

        Assert.Equal([own.Id], await ListAsync(oldCoach));
        Assert.Equal([ofTeam.Id], await ListAsync(newCoach));
        Assert.Equal(HttpStatusCode.NotFound, (await oldCoach.GetAsync(new Uri($"/api/v1/bookings/{ofTeam.Id}", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await MoveAsync(oldCoach, ofTeam.Id, court.Id, At(154, 16))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await oldCoach.PostAsJsonAsync($"/api/v1/bookings/{ofTeam.Id}/cancel", new { reason = "x" })).StatusCode);
        await ReadAsync(await MoveAsync(newCoach, ofTeam.Id, court.Id, At(154, 16)));

        // The home page counts the same bookings.
        await StartInAsync(ofTeam.Id, TimeSpan.FromDays(2));
        async Task<int> UpcomingAsync(HttpClient client)
        {
            using var home = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/v1/me/home", UriKind.Relative)));
            return home.RootElement.GetProperty("coach").GetProperty("upcomingBookings").GetInt32();
        }
        Assert.Equal((0, 1), (await UpcomingAsync(oldCoach), await UpcomingAsync(newCoach)));
    }
}
