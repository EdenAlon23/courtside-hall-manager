using System.Net.Http.Json;

using Courtside.Core.Abstractions;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Data.Persistence;
using Courtside.Data.Seed;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Courtside.Api.IntegrationTests;

/// <summary>The weekly template itself; no database.</summary>
public sealed class DemoScheduleTemplateTests
{
    private static readonly DateOnly Sunday = new(2027, 1, 3);

    private static IEnumerable<DemoScheduleTemplate.Slot[]> Days =>
        Enumerable.Range(0, 7).Select(i => DemoScheduleTemplate.For(Sunday.AddDays(i)).ToArray());

    private static bool SameTime(DemoScheduleTemplate.Slot a, DemoScheduleTemplate.Slot b) =>
        a.Start < b.Start.AddMinutes(b.Minutes) && b.Start < a.Start.AddMinutes(a.Minutes);

    [Fact]
    public void EveryDay_HasFourToSixBookings_WithoutClashes()
    {
        foreach (var day in Days)
        {
            Assert.InRange(day.Length, 4, 6);
            foreach (var (a, b) in day.SelectMany((a, i) => day.Skip(i + 1).Select(b => (a, b))).Where(p => SameTime(p.a, p.b)))
            {
                Assert.False(a.Court == b.Court && CourtAreas.Overlap(a.Area, b.Area), $"{a} / {b}");
                // Also not the two demo teams at once: one demo player is on both.
                Assert.False(a.Team is not null && b.Team is not null, $"{a} / {b}");
            }
        }
    }

    [Fact]
    public void TheWeek_HasHalfPairs_MostlyEvenings_AndLeavesRoom()
    {
        var week = DemoScheduleTemplate.Week;

        Assert.Contains(week, a => a.Area == CourtArea.HalfA && week.Any(b => b == a with { Area = CourtArea.HalfB, Team = b.Team }));
        Assert.All(week.Where(s => s.Area != CourtArea.Full), s => Assert.NotEqual(2, s.Court)); // court 3 can't be split
        Assert.True(week.Count(s => s.Start.Hour >= 16) >= week.Count * 0.7);
        Assert.Contains(week, s => s.Start.Hour < 12);
        Assert.All(Days, day =>
        {
            var eveningHours = day.Where(s => s.Start.Hour >= 16).Sum(s => s.Minutes / 60.0 * (s.Area == CourtArea.Full ? 1 : 0.5));
            Assert.True(eveningHours <= 9, $"{day[0].Day}: {eveningHours} of 18 evening court hours are taken");
        });
    }

    [Fact]
    public void RowIds_AreStable_AndNeverRepeat()
    {
        var slot = DemoScheduleTemplate.For(Sunday).First();
        // Pinned: a changed formula would add every booking a second time on the live demo.
        Assert.Equal(Guid.Parse("7ee7be19-85e8-8d30-9172-15499747c737"), DemoScheduleTemplate.BookingId(Sunday, slot));

        var ids = Enumerable.Range(0, 60).Select(Sunday.AddDays)
            .SelectMany(d => DemoScheduleTemplate.For(d).SelectMany(s =>
                new[] { DemoScheduleTemplate.BookingId(d, s), DemoScheduleTemplate.EventId(d, s), DemoScheduleTemplate.PaymentId(d, s) }))
            .ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Answers_AreStable_VaryPerPlayer_AndGrowTowardsTheEvent()
    {
        var events = Enumerable.Range(0, 200).Select(i => new Guid(i, 1, 1, [1, 2, 3, 4, 5, 6, 7, 8])).ToList();
        var players = Enumerable.Range(0, 6).Select(i => new Guid(i, 2, 2, [1, 2, 3, 4, 5, 6, 7, 8])).ToList();

        var rates = players.ConvertAll(p => events.Count(e => DemoScheduleTemplate.AnswerFor(e, p, true) is not null) / 200.0);
        Assert.All(rates, r => Assert.InRange(r, 0.55, 0.99));
        Assert.True(rates.Distinct().Count() > 1);
        foreach (var (e, p) in events.SelectMany(e => players.Select(p => (e, p))))
        {
            var early = DemoScheduleTemplate.AnswerFor(e, p, hasStarted: false);
            Assert.True(early is null || early == DemoScheduleTemplate.AnswerFor(e, p, hasStarted: true));
        }
        Assert.InRange(events.Count(e => !DemoScheduleTemplate.IsPaid(e)), 8, 35); // about one in ten of 200
    }
}

/// <summary>
/// The refresher against a real database of its own, so its bookings never get in the way of the shared one. Each test
/// moves the clock to a different part of the calendar, which keeps the tests apart from each other as well.
/// </summary>
public sealed class DemoScheduleRefresherTests(CourtsideApiFactory factory) : IClassFixture<CourtsideApiFactory>
{
    private sealed class ShiftedClock(int days) : IClock
    {
        public DateTimeOffset UtcNow { get; } = DateTimeOffset.UtcNow.AddDays(days);
        public TimeZoneInfo HallTimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");
        public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(UtcNow, HallTimeZone).DateTime);

        public DateTimeOffset Utc(DateOnly date, TimeOnly time) => new(TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time), HallTimeZone), TimeSpan.Zero);
    }

    private sealed record HomeBody(int EventsAwaitingMyAnswer);

    private async Task<DemoScheduleResult> RefreshAsync(IClock clock)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await ActivatorUtilities.CreateInstance<DemoScheduleRefresher>(scope.ServiceProvider, clock).RefreshAsync(CancellationToken.None);
    }

    private async Task<T> InDbAsync<T>(Func<CourtsideDbContext, Task<T>> work)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var result = await work(db);
        await db.SaveChangesAsync();
        return result;
    }

    private static List<(DateOnly Date, DemoScheduleTemplate.Slot Slot)> Plan(ShiftedClock clock) =>
        [.. Enumerable.Range(-DemoScheduleTemplate.DaysBack, DemoScheduleTemplate.DaysBack + DemoScheduleTemplate.DaysAhead + 1)
            .Select(clock.Today.AddDays)
            .SelectMany(d => DemoScheduleTemplate.For(d).Select(s => (d, s)))];

    private Task<List<Booking>> PlannedBookingsAsync(ShiftedClock clock)
    {
        var ids = Plan(clock).ConvertAll(p => DemoScheduleTemplate.BookingId(p.Date, p.Slot));
        return InDbAsync(db => db.Bookings.AsNoTracking().Include(b => b.Payments).Where(b => ids.Contains(b.Id)).ToListAsync());
    }

    private static Booking VisitorBooking(Guid courtId, Guid userId, DateTimeOffset start, int minutes) => new()
    {
        Id = Guid.CreateVersion7(),
        CourtId = courtId,
        BookedByUserId = userId,
        StartUtc = start,
        EndUtc = start.AddMinutes(minutes),
        Status = BookingStatus.Confirmed,
        Price = 1m,
        Notes = "visitor",
        CreatedAt = start,
        UpdatedAt = start,
    };

    [Fact]
    public async Task FillsTheWholeWindow_WithoutOverlaps_AndASecondRunAddsNothing()
    {
        var clock = new ShiftedClock(100);

        var first = await RefreshAsync(clock);
        var second = await RefreshAsync(clock);
        var bookings = await PlannedBookingsAsync(clock);

        Assert.Equal(Plan(clock).Count, first.Bookings);
        Assert.True(first.Answers > 0);
        Assert.Equal(new DemoScheduleResult(0, 0, 0), second);
        Assert.Equal(first.Bookings, bookings.Count);
        Assert.All(bookings, b => Assert.Equal(BookingStatus.Confirmed, b.Status));
        foreach (var (a, b) in bookings.SelectMany((a, i) => bookings.Skip(i + 1).Select(b => (a, b))).Where(p => p.a.StartUtc < p.b.EndUtc && p.b.StartUtc < p.a.EndUtc))
        {
            Assert.False(a.CourtId == b.CourtId && CourtAreas.Overlap(a.Area, b.Area));
            Assert.False(a.TeamId is not null && a.TeamId == b.TeamId);
        }

        // Paid in full or not at all, about nine in ten, and never "paid" in the future.
        Assert.All(bookings, b => Assert.Contains(b.Payments.Sum(p => p.Amount), new[] { 0m, b.Price }));
        Assert.InRange(bookings.Count(b => b.Payments.Count == 0), 1, bookings.Count / 4);
        Assert.All(bookings.SelectMany(b => b.Payments), p => Assert.True(p.PaidAt <= clock.UtcNow));

        // Court 1 at a peak hour: Sunday 17:00-18:30 is 1.5 hours at the peak rate of 220.
        var sunday = Plan(clock).First(p => p.Slot is { Day: DayOfWeek.Sunday, Start.Hour: 17 });
        Assert.Equal(330m, bookings.Single(b => b.Id == DemoScheduleTemplate.BookingId(sunday.Date, sunday.Slot)).Price);
    }

    [Fact]
    public async Task Practices_AreAnsweredByMostPlayersOnceTheyStart_AndNeverByTheDemoLogin()
    {
        var clock = new ShiftedClock(200);
        await RefreshAsync(clock);

        var bookings = await PlannedBookingsAsync(clock);
        var ids = bookings.Where(b => b.TeamId is not null).Select(b => (Guid?)b.Id).ToList();
        var events = await InDbAsync(db => db.TeamEvents.AsNoTracking().Include(e => e.Rsvps).Where(e => ids.Contains(e.BookingId)).ToListAsync());
        var demoPlayer = await InDbAsync(db => db.Players.Where(p => p.User!.Email == "player@courtside.demo").Select(p => p.Id).SingleAsync());
        var past = events.Where(e => e.StartUtc <= clock.UtcNow).ToList();
        var soon = events.Where(e => e.StartUtc > clock.UtcNow && e.StartUtc < clock.UtcNow.AddDays(7)).ToList();

        Assert.Equal(ids.Count, events.Count);
        Assert.All(events, e => Assert.DoesNotContain(e.Rsvps, r => r.PlayerId == demoPlayer));
        Assert.All(events.Where(e => e.StartUtc >= clock.UtcNow.AddDays(7)), e => Assert.Empty(e.Rsvps));
        Assert.True(past.Average(e => e.Rsvps.Count) >= 2, "most of the 4 players without a login answered");
        Assert.True(soon.Sum(e => e.Rsvps.Count) > 0);
        Assert.True(soon.Average(e => e.Rsvps.Count) < past.Average(e => e.Rsvps.Count));
        Assert.All(events.SelectMany(e => e.Rsvps.Select(r => (e, r))), x => Assert.True(x.r.RespondedAt <= clock.UtcNow && x.r.RespondedAt < x.e.StartUtc));
    }

    [Fact]
    public async Task Today_ThePlayerHasSomethingToAnswer_AndEventsBeforeJoiningStayUnanswered()
    {
        await RefreshAsync(new ShiftedClock(0));

        var player = await factory.LoginAsDemoAsync("Player");
        var home = await player.GetFromJsonAsync<HomeBody>(new Uri("/api/v1/me/home", UriKind.Relative));
        var beforeJoining = await InDbAsync(db => db.EventRsvps
            .CountAsync(r => db.TeamMembers.Any(m => m.PlayerId == r.PlayerId && m.TeamId == r.Event!.TeamId && m.JoinedAt > r.Event.StartUtc)));

        Assert.True(home!.EventsAwaitingMyAnswer >= 3);
        Assert.Equal(0, beforeJoining);
    }

    [Fact]
    public async Task AVisitorsBooking_IsNeverTouched_AndItsSlotIsSkipped()
    {
        var clock = new ShiftedClock(300);
        var (date, slot) = Plan(clock).First(p => p.Slot is { Day: DayOfWeek.Sunday, Court: 0, Team: 0 } && p.Date > clock.Today);
        var visitor = await InDbAsync(async db =>
        {
            var court = await db.Courts.SingleAsync(c => c.Name == "מגרש 1");
            var user = await db.Users.SingleAsync(u => u.Email == "coach@courtside.demo");
            var row = VisitorBooking(court.Id, user.Id, clock.Utc(date, slot.Start).AddMinutes(30), 60);
            db.Bookings.Add(row);
            return row;
        });

        var result = await RefreshAsync(clock);
        var stored = await InDbAsync(db => db.Bookings.AsNoTracking().SingleAsync(b => b.Id == visitor.Id));

        Assert.Equal(Plan(clock).Count - 1, result.Bookings);
        Assert.Equal(0, result.LostRaces);
        Assert.DoesNotContain(await PlannedBookingsAsync(clock), b => b.Id == DemoScheduleTemplate.BookingId(date, slot));
        Assert.Equal((visitor.StartUtc, visitor.Status, "visitor", visitor.CourtId), (stored.StartUtc, stored.Status, stored.Notes, stored.CourtId));
    }

    [Fact]
    public async Task ATeamThatIsBusyElsewhere_GetsNoSecondBooking()
    {
        var clock = new ShiftedClock(400);
        var (date, slot) = Plan(clock).First(p => p.Slot is { Day: DayOfWeek.Sunday, Team: 0 } && p.Date > clock.Today);
        await InDbAsync(async db =>
        {
            var team = await db.Teams.SingleAsync(t => t.Name == "הפועל נוער (דמו)");
            var start = clock.Utc(date, slot.Start);
            db.TeamEvents.Add(new TeamEvent
            {
                Id = Guid.CreateVersion7(),
                TeamId = team.Id,
                Type = TeamEventType.Game,
                Title = "away",
                StartUtc = start,
                EndUtc = start.AddHours(1),
                CreatedByUserId = team.CoachUserId,
                CreatedAt = start,
            });
            return 0;
        });

        await RefreshAsync(clock);

        Assert.DoesNotContain(await PlannedBookingsAsync(clock), b => b.Id == DemoScheduleTemplate.BookingId(date, slot));
    }

    [Fact]
    public async Task ACancelledOrMovedDemoBooking_StaysThatWay()
    {
        var clock = new ShiftedClock(500);
        await RefreshAsync(clock);
        var team = Plan(clock).Where(p => p.Slot.Team is not null && p.Date > clock.Today && p.Date < clock.Today.AddDays(6)).ToList();
        var (cancelledId, movedId) = (DemoScheduleTemplate.BookingId(team[0].Date, team[0].Slot), DemoScheduleTemplate.BookingId(team[1].Date, team[1].Slot));
        var movedTo = clock.Utc(team[1].Date, new TimeOnly(13, 0));
        await InDbAsync(async db =>
        {
            (await db.Bookings.SingleAsync(b => b.Id == cancelledId)).Status = BookingStatus.Cancelled;
            (await db.TeamEvents.SingleAsync(e => e.BookingId == cancelledId)).IsCancelled = true;
            var moved = await db.Bookings.SingleAsync(b => b.Id == movedId);
            (moved.StartUtc, moved.EndUtc) = (movedTo, movedTo.AddHours(1));
            var practice = await db.TeamEvents.Include(e => e.Rsvps).SingleAsync(e => e.BookingId == movedId);
            (practice.StartUtc, practice.EndUtc) = (movedTo, movedTo.AddHours(1));
            practice.Rsvps.Clear();
            return 0;
        });

        var again = await RefreshAsync(clock);
        var after = (await PlannedBookingsAsync(clock)).ToDictionary(b => b.Id);

        Assert.Equal(new DemoScheduleResult(0, 0, 0), again);
        Assert.Equal(BookingStatus.Cancelled, after[cancelledId].Status);
        Assert.Equal(movedTo, after[movedId].StartUtc);
    }

    [Fact]
    public async Task ClosedHoursAndInactiveCourts_AreSkipped()
    {
        var clock = new ShiftedClock(600);
        async Task SetAsync(TimeOnly close, bool active) => await InDbAsync(async db =>
        {
            (await db.HallSettings.SingleAsync()).CloseTime = close;
            (await db.Courts.SingleAsync(c => c.Name == "מגרש 3")).IsActive = active;
            return 0;
        });

        await SetAsync(new TimeOnly(19, 0), false);
        DemoScheduleResult result;
        try
        {
            result = await RefreshAsync(clock);
        }
        finally
        {
            await SetAsync(new TimeOnly(23, 0), true);
        }

        Assert.Equal(Plan(clock).Count(p => p.Slot.Court != 2 && p.Slot.Start.AddMinutes(p.Slot.Minutes) <= new TimeOnly(19, 0)), result.Bookings);
    }

    [Fact]
    public async Task RunsThatRaceEachOther_NeverFail_AndLeaveOneScheduleBehind()
    {
        var clock = new ShiftedClock(700);

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => RefreshAsync(clock)));
        await RefreshAsync(clock); // the next tick picks up whatever a lost race left out

        Assert.Equal(Plan(clock).Count, (await PlannedBookingsAsync(clock)).Count);
        Assert.True(results.Sum(r => r.Bookings) <= Plan(clock).Count);
    }

    [Fact]
    public async Task WhenDaysPass_NewDaysAreAdded_AndOldPracticesGetAnswers()
    {
        var (before, after) = (new ShiftedClock(800), new ShiftedClock(808));
        await RefreshAsync(before);
        var known = (await PlannedBookingsAsync(before)).Select(b => b.Id).ToHashSet();
        var passed = Plan(before)
            .Where(p => p.Slot.Team is not null && p.Date > before.Today && p.Date < after.Today)
            .Select(p => DemoScheduleTemplate.EventId(p.Date, p.Slot)).ToList();
        Task<int> AnswersAsync() => InDbAsync(db => db.EventRsvps.CountAsync(r => passed.Contains(r.EventId)));
        var early = await AnswersAsync();

        var result = await RefreshAsync(after);

        var newDays = Plan(after).Where(p => p.Date > before.Today.AddDays(DemoScheduleTemplate.DaysAhead)).ToList();
        Assert.Equal(8, newDays.Select(p => p.Date).Distinct().Count());
        Assert.Equal(newDays.Count, result.Bookings);
        Assert.Equal(newDays.Count, (await PlannedBookingsAsync(after)).Count(b => !known.Contains(b.Id)));
        Assert.True(await AnswersAsync() > early + passed.Count, "at least one more answer per practice on average");
        Assert.Equal(new DemoScheduleResult(0, 0, 0), await RefreshAsync(after));
    }

    [Fact]
    public async Task ATeamGivenToAnotherCoach_GetsNoDemoBookings()
    {
        var clock = new ShiftedClock(900);
        Task SetCoachAsync(string email) => InDbAsync(async db =>
        {
            (await db.Teams.SingleAsync(t => t.Name == "מכבי בוגרים (דמו)")).CoachUserId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
            return 0;
        });

        await SetCoachAsync("admin@courtside.demo");
        DemoScheduleResult result;
        try
        {
            result = await RefreshAsync(clock);
        }
        finally
        {
            await SetCoachAsync("coach@courtside.demo");
        }

        Assert.Equal(Plan(clock).Count(p => p.Slot.Team != 1), result.Bookings);
    }

    [Fact]
    public async Task ARealPlayerOnADemoTeam_IsNeverAnsweredFor()
    {
        var clock = new ShiftedClock(1000);
        var added = await InDbAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var team = await db.Teams.SingleAsync(t => t.Name == "הפועל נוער (דמו)");
            var player = new Player { Id = Guid.CreateVersion7(), FullName = "Added by a visitor", PhoneE164 = "+972500000996", CreatedAt = now, UpdatedAt = now };
            db.AddRange(player, new TeamMember { TeamId = team.Id, PlayerId = player.Id, JoinedAt = now });
            return player.Id;
        });

        var result = await RefreshAsync(clock);

        Assert.True(result.Answers > 0);
        Assert.Equal(0, await InDbAsync(db => db.EventRsvps.CountAsync(r => r.PlayerId == added)));
    }

    /// <summary>Every visitor shares the demo player's five bookings, so old ones make room for the next visitor.</summary>
    [Fact]
    public async Task TheDemoPlayersOldPrivateBookings_AreReleased_AndNobodyElsesIsTouched()
    {
        var clock = new ShiftedClock(1100);
        var (released, kept) = await InDbAsync(async db =>
        {
            var users = await db.Users.Where(u => u.Email.EndsWith("@courtside.demo")).ToDictionaryAsync(u => u.Email, u => u.Id);
            var (player, coach, admin) = (users["player@courtside.demo"], users["coach@courtside.demo"], users["admin@courtside.demo"]);
            var teamId = await db.Teams.Where(t => t.Name == "הפועל נוער (דמו)").Select(t => t.Id).SingleAsync();
            var now = clock.UtcNow;
            // A real person, with a name and an address as close to the demo player's as they can get.
            var person = new User { Id = Guid.CreateVersion7(), FullName = "עומר השחקן (דמו)", Email = "xplayer@courtside.demo.test", PasswordHash = "x", Role = UserRole.Player, CreatedAt = now, UpdatedAt = now };
            var court = new Court { Id = Guid.CreateVersion7(), Name = "Release", HourlyRate = 1m, SortOrder = 99, CreatedAt = now, UpdatedAt = now };
            db.AddRange(person, court);
            var slot = 0;
            Guid Add(Guid userId, double createdHoursAgo, BookingStatus status = BookingStatus.Confirmed, Guid? team = null, DateTimeOffset? start = null)
            {
                var row = VisitorBooking(court.Id, userId, start ?? now.AddHours(1 + (2 * slot++)), 60);
                (row.CreatedAt, row.Status, row.TeamId) = (now.AddHours(-createdHoursAgo), status, team);
                db.Bookings.Add(row);
                return row.Id;
            }
            return (
                new[] { Add(player, 2.1), Add(player, 48, BookingStatus.Pending) },
                new[]
                {
                    Add(player, 1.9), Add(player, 48, team: teamId), Add(player, 48, start: now.AddHours(-0.5)),
                    Add(coach, 48), Add(admin, 48), Add(person.Id, 48), Add(person.Id, 48, BookingStatus.Pending),
                });
        });
        Task<Dictionary<Guid, Booking>> RowsAsync(Guid[] ids) => InDbAsync(db => db.Bookings.AsNoTracking().Where(b => ids.Contains(b.Id)).ToDictionaryAsync(b => b.Id));
        var before = await RowsAsync(kept);

        var first = await RefreshAsync(clock);
        var second = await RefreshAsync(clock);

        Assert.Equal((2, 0), (first.Released, second.Released));
        Assert.All(await RowsAsync(released), b => Assert.Equal((BookingStatus.Cancelled, false, clock.UtcNow.ToUnixTimeMilliseconds()),
            (b.Value.Status, b.Value.IsLateCancellation, b.Value.CancelledAt!.Value.ToUnixTimeMilliseconds())));
        Assert.All(await RowsAsync(kept), b => Assert.Equal((before[b.Key].Status, before[b.Key].Version), (b.Value.Status, b.Value.Version)));
    }
}
