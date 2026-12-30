using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Courtside.Api.IntegrationTests;

/// <summary>docs/api-contracts/home-summary.md. Each test uses its own coach, team and player, because the database is shared.</summary>
[Collection(nameof(ApiTestGroup))]
public sealed class HomeEndpointsTests(CourtsideApiFactory factory)
{
    private static readonly Uri Home = new("/api/v1/me/home", UriKind.Relative);
    private static readonly TimeZoneInfo HallTz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");

    private sealed record EventBody(Guid Id, string? MyRsvp, int RosterCount);

    private sealed record BookingBody(Guid Id, string Status, DateTime StartLocal);

    private sealed record CoachBody(int TeamCount, int UpcomingBookings, int MissingAnswers);

    private sealed record AdminBody(int PendingApprovals, decimal OutstandingTotal, int OutstandingCount, double TodayUtilization, double WeekUtilization);

    private sealed record HomeBody(
        DateOnly Date, int UnreadMessages, EventBody? NextEvent, int EventsAwaitingMyAnswer, List<BookingBody> TodayBookings, CoachBody? Coach, AdminBody? Admin);

    private sealed record DebtsBody(List<JsonElement> Rows, decimal TotalOutstanding);

    private sealed record UtilizationTotal(double Utilization);

    private sealed record UtilizationBody(UtilizationTotal Total);

    private static DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, HallTz).DateTime);

    private static DateTimeOffset TodayAt(int hour) =>
        new(TimeZoneInfo.ConvertTimeToUtc(Today().ToDateTime(new TimeOnly(hour, 0)), HallTz), TimeSpan.Zero);

    private static async Task<HomeBody> GetHomeAsync(HttpClient client) => (await client.GetFromJsonAsync<HomeBody>(Home))!;

    private async Task InDbAsync(Func<CourtsideDbContext, Task> work)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        await work(db);
        await db.SaveChangesAsync();
    }

    private async Task<(HttpClient Client, Guid Id)> NewCoachAsync()
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        var client = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        var id = Guid.Empty;
        await InDbAsync(async db => id = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        return (client, id);
    }

    private static Team NewTeam(Guid coachId, bool active = true) =>
        new() { Id = Guid.CreateVersion7(), Name = $"H {Guid.NewGuid():N}"[..20], CoachUserId = coachId, IsActive = active, CreatedAt = DateTimeOffset.UtcNow };

    private static Court NewCourt() => new()
    {
        Id = Guid.CreateVersion7(),
        Name = $"H-{Guid.NewGuid():N}"[..14],
        HourlyRate = 100m,
        SortOrder = 700,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    private static Player NewPlayer(Guid? userId = null) => new()
    {
        Id = Guid.CreateVersion7(),
        FullName = "P",
        PhoneE164 = "+972500000998",
        UserId = userId,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    private static TeamMember Member(Team team, Player player) => new() { TeamId = team.Id, PlayerId = player.Id, JoinedAt = DateTimeOffset.UtcNow };

    private static TeamEvent Event(Team team, double daysAhead, bool cancelled = false) => new()
    {
        Id = Guid.CreateVersion7(),
        TeamId = team.Id,
        Type = TeamEventType.Practice,
        Title = "אימון",
        StartUtc = DateTimeOffset.UtcNow.AddDays(daysAhead),
        EndUtc = DateTimeOffset.UtcNow.AddDays(daysAhead).AddHours(2),
        IsCancelled = cancelled,
        CreatedByUserId = team.CoachUserId,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private static EventRsvp Answer(TeamEvent e, Player p) => new() { EventId = e.Id, PlayerId = p.Id, Status = RsvpStatus.Going, RespondedAt = DateTimeOffset.UtcNow };

    private static Booking Book(Court court, Guid bookedBy, DateTimeOffset start, Team? team = null, BookingStatus status = BookingStatus.Confirmed) => new()
    {
        Id = Guid.CreateVersion7(),
        CourtId = court.Id,
        TeamId = team?.Id,
        BookedByUserId = bookedBy,
        StartUtc = start,
        EndUtc = start.AddHours(1),
        Status = status,
        Price = 100m,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    [Fact]
    public async Task Anonymous_Gets401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Home)).StatusCode);
    }

    [Fact]
    public async Task Player_SeesTheirOwnDay_AndNoBookings()
    {
        var (_, coachId) = await NewCoachAsync();
        var email = $"player-{Guid.NewGuid():N}@courtside.test";
        const string password = "Another!Player2026";
        (await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register", new { fullName = "Home Player", email, password, acceptedPrivacyPolicy = true })).EnsureSuccessStatusCode();
        var client = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);

        var empty = await GetHomeAsync(client); // no player card yet
        var team = NewTeam(coachId);
        var (cancelled, open, answered, far) = (Event(team, 1, cancelled: true), Event(team, 2), Event(team, 3), Event(team, 10));
        await InDbAsync(async db =>
        {
            var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
            var (player, court) = (NewPlayer(userId), NewCourt());
            db.AddRange(team, player, court, Member(team, player), cancelled, open, answered, far, Answer(answered, player));
            db.Add(Book(court, coachId, TodayAt(12), team));
            for (var i = 0; i < 3; i++)
            {
                var message = new Message { Id = Guid.CreateVersion7(), SenderUserId = coachId, TeamId = team.Id, Body = "hi", CreatedAt = DateTimeOffset.UtcNow };
                message.Recipients.Add(new MessageRecipient
                {
                    Id = Guid.CreateVersion7(),
                    PlayerId = player.Id,
                    Channel = NotificationChannel.InApp,
                    Status = DeliveryStatus.Delivered,
                    ReadAt = i == 0 ? DateTimeOffset.UtcNow : null,
                    NextAttemptAt = DateTimeOffset.UtcNow,
                });
                db.Add(message);
            }
        });
        var home = await GetHomeAsync(client);

        Assert.Equal((0, 0), (empty.UnreadMessages, empty.EventsAwaitingMyAnswer));
        Assert.Null(empty.NextEvent);
        Assert.Equal(Today(), home.Date);
        Assert.Equal(2, home.UnreadMessages);
        Assert.Equal(open.Id, home.NextEvent!.Id);
        Assert.Null(home.NextEvent.MyRsvp);
        Assert.Equal(1, home.EventsAwaitingMyAnswer);
        Assert.Empty(home.TodayBookings);
        Assert.Null(home.Coach);
        Assert.Null(home.Admin);

        // After answering, the same event carries the answer and no longer waits.
        (await client.PutAsJsonAsync($"/api/v1/events/{open.Id}/rsvp", new { status = "Maybe" })).EnsureSuccessStatusCode();
        var after = await GetHomeAsync(client);
        Assert.Equal("Maybe", after.NextEvent!.MyRsvp);
        Assert.Equal(0, after.EventsAwaitingMyAnswer);
    }

    [Fact]
    public async Task Coach_SeesOnlyTheirOwnTeamsAndBookings()
    {
        var (coach, coachId) = await NewCoachAsync();
        var (other, otherId) = await NewCoachAsync();
        var (mine, inactive, foreign) = (NewTeam(coachId), NewTeam(coachId, active: false), NewTeam(otherId));
        var (first, second) = (NewCourt(), NewCourt());
        var late = Book(first, coachId, TodayAt(14), mine);
        var early = Book(first, coachId, TodayAt(9), status: BookingStatus.Pending);
        var byAdminForMyTeam = Book(second, otherId, TodayAt(11), mine, BookingStatus.Completed);
        var foreignToday = Book(second, otherId, TodayAt(16), foreign);
        var nextWeek = DateTimeOffset.UtcNow.AddDays(3);
        await InDbAsync(db =>
        {
            var (stays, silent, left) = (NewPlayer(), NewPlayer(), NewPlayer());
            var (soon, soonToo) = (Event(mine, 1), Event(mine, 2));
            db.AddRange(mine, inactive, foreign, first, second, stays, silent, left, Member(mine, stays), Member(mine, silent), Member(foreign, left));
            db.AddRange(soon, soonToo, Event(mine, 2.5, cancelled: true), Event(mine, 9), Event(foreign, 1), Answer(soon, stays));
            db.Add(Answer(soon, left)); // no longer on the roster, so it does not fill a roster place
            db.AddRange(late, early, byAdminForMyTeam, foreignToday, Book(first, coachId, TodayAt(18), mine, BookingStatus.Cancelled));
            db.AddRange(
                Book(first, coachId, nextWeek, mine), Book(second, coachId, nextWeek, status: BookingStatus.Pending),
                Book(first, coachId, nextWeek.AddHours(3), mine, BookingStatus.Cancelled), Book(second, otherId, nextWeek.AddHours(3), foreign),
                Book(first, coachId, nextWeek.AddDays(6), mine));
            return Task.CompletedTask;
        });

        var home = await GetHomeAsync(coach);
        var theirs = await GetHomeAsync(other);

        Assert.Equal([early.Id, byAdminForMyTeam.Id, late.Id], home.TodayBookings.Select(b => b.Id));
        var stillToCome = new[] { early, late }.Count(b => b.StartUtc > DateTimeOffset.UtcNow);
        Assert.Equal(new CoachBody(TeamCount: 1, UpcomingBookings: 2 + stillToCome, MissingAnswers: 3), home.Coach);
        Assert.Equal(0, home.EventsAwaitingMyAnswer); // they coach the team, they don't play in it
        Assert.Equal(2, home.NextEvent!.RosterCount);
        Assert.Null(home.Admin);
        Assert.DoesNotContain(theirs.TodayBookings, b => b.Id == late.Id || b.Id == early.Id);
        Assert.Equal(1, theirs.Coach!.MissingAnswers);
    }

    [Fact]
    public async Task Admin_GetsTheSameNumbersAsTheReports_AndEveryBooking()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var (_, coachId) = await NewCoachAsync();
        var before = await GetHomeAsync(admin);
        var court = NewCourt();
        var today = Book(court, coachId, TodayAt(10));
        await InDbAsync(db =>
        {
            db.AddRange(court, today);
            db.AddRange(
                Book(court, coachId, DateTimeOffset.UtcNow.AddDays(20), status: BookingStatus.Pending),
                Book(court, coachId, DateTimeOffset.UtcNow.AddDays(-20), status: BookingStatus.Pending)); // started: nothing left to approve
            return Task.CompletedTask;
        });

        var home = await GetHomeAsync(admin);
        var debts = (await admin.GetFromJsonAsync<DebtsBody>(new Uri("/api/v1/reports/outstanding-payments", UriKind.Relative)))!;
        async Task<double> UtilizationAsync(DateOnly to) =>
            (await admin.GetFromJsonAsync<UtilizationBody>(new Uri($"/api/v1/reports/utilization?from={Today():yyyy-MM-dd}&to={to:yyyy-MM-dd}", UriKind.Relative)))!.Total.Utilization;

        Assert.Contains(home.TodayBookings, b => b.Id == today.Id);
        Assert.Null(home.Coach);
        Assert.Equal(before.Admin!.PendingApprovals + 1, home.Admin!.PendingApprovals);
        Assert.Equal(debts.TotalOutstanding, home.Admin.OutstandingTotal);
        Assert.Equal(debts.Rows.Count, home.Admin.OutstandingCount);
        Assert.Equal(await UtilizationAsync(Today()), home.Admin.TodayUtilization);
        Assert.Equal(await UtilizationAsync(Today().AddDays(6)), home.Admin.WeekUtilization);
        Assert.True(home.Admin.TodayUtilization > 0);
    }
}
