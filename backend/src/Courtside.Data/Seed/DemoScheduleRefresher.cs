using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Courtside.Data.Seed;

/// <summary>What one run added. <paramref name="LostRaces"/> days (or the answers) were rolled back and are retried on the next run.</summary>
/// <param name="Released">Old private bookings of the shared demo player that were cancelled.</param>
public sealed record DemoScheduleResult(int Bookings, int Answers, int LostRaces, int Released = 0);

/// <summary>
/// Keeps the public demo hall looking used: fills the days around today from <see cref="DemoScheduleTemplate"/>.
/// The schedule only ever inserts. Row ids come from the date and the slot, so an existing id (also one a visitor moved or
/// cancelled) is left alone, and a slot that clashes with anything already booked is skipped.
/// The one thing it changes is the demo player's own old private bookings, which it cancels for the next visitor.
/// </summary>
public sealed partial class DemoScheduleRefresher(
    CourtsideDbContext db,
    IUnitOfWork unitOfWork,
    IBookingRepository bookingRepository,
    IBookingCalculator calculator,
    IClock clock,
    ILogger<DemoScheduleRefresher> logger)
{
    /// <summary>How long a visitor can count on a booking they made as the shared demo player.</summary>
    private static readonly TimeSpan DemoPlayerBookingAge = TimeSpan.FromHours(2);

    private sealed record PlannedSlot(DateOnly Date, DemoScheduleTemplate.Slot Slot, Court Court, Team? Team, DateTimeOffset StartUtc, DateTimeOffset EndUtc);

    /// <summary>Time that is taken: a booking on a court, a team's event, or both.</summary>
    private sealed record Taken(Guid? CourtId, CourtArea Area, Guid? TeamId, DateTimeOffset StartUtc, DateTimeOffset EndUtc);

    public async Task<DemoScheduleResult> RefreshAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var released = await ReleaseDemoPlayerBookingsAsync(now, ct);
        var planned = await PlanAsync(now, ct);
        if (planned.Count == 0)
        {
            return new DemoScheduleResult(0, 0, 0, released);
        }

        var (bookings, lostDays) = await AddBookingsAsync(planned, now, ct);
        var (answers, answersLost) = await AddAnswersAsync(planned, now, ct);
        return new DemoScheduleResult(bookings, answers, lostDays + (answersLost ? 1 : 0), released);
    }

    /// <summary>
    /// All visitors share the demo player and its five upcoming bookings, so the ones made a while ago are cancelled. The
    /// schedule itself books as the demo admin and coach only, so none of these is its own. Never "late": the hall
    /// releases them, and nobody owes anything for it.
    /// </summary>
    private async Task<int> ReleaseDemoPlayerBookingsAsync(DateTimeOffset now, CancellationToken ct)
    {
        var playerId = await db.Users.Where(u => u.Email == DemoDataSeeder.PlayerEmail).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(ct);
        if (playerId is not { } userId)
        {
            return 0;
        }

        var released = 0;
        await unitOfWork.ExecuteSeriallyAsync(async opCt =>
        {
            var old = (await bookingRepository.ListUpcomingPrivateForUpdateAsync(userId, now, opCt))
                .Where(b => b.CreatedAt < now - DemoPlayerBookingAge)
                .ToList();
            old.ForEach(b => b.Cancel(reason: null, isLate: false, now));
            released = old.Count;
        }, ct);
        db.ChangeTracker.Clear();
        return released;
    }

    /// <summary>Every template slot in the window that today's courts, teams and opening hours allow.</summary>
    private async Task<List<PlannedSlot>> PlanAsync(DateTimeOffset now, CancellationToken ct)
    {
        // Match by name, like the seeder: courts and teams that visitors add never receive demo bookings.
        var courtNames = DemoDataSeeder.DemoCourtNames;
        var teamNames = DemoDataSeeder.DemoTeamNames;
        var courts = await db.Courts.AsNoTracking().Where(c => c.IsActive && courtNames.Contains(c.Name)).ToDictionaryAsync(c => c.Name, ct);
        // A demo team that was handed to another coach is a real team now: the demo coach may not book for it any more.
        var teams = await db.Teams.AsNoTracking()
            .Where(t => t.IsActive && teamNames.Contains(t.Name) && t.Coach!.Email == DemoDataSeeder.CoachEmail)
            .ToDictionaryAsync(t => t.Name, ct);
        var settings = await db.HallSettings.AsNoTracking().SingleAsync(ct);

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, clock.HallTimeZone).DateTime);
        var planned = new List<PlannedSlot>();
        for (var offset = -DemoScheduleTemplate.DaysBack; offset <= DemoScheduleTemplate.DaysAhead; offset++)
        {
            var date = today.AddDays(offset);
            foreach (var slot in DemoScheduleTemplate.For(date))
            {
                Team? team = null;
                if (!courts.TryGetValue(courtNames[slot.Court], out var court)
                    || (slot.Area.IsHalf() && !court.AllowsHalfBooking)
                    || (slot.Team is { } teamIndex && !teams.TryGetValue(teamNames[teamIndex], out team))
                    || calculator.TryGetStartUtc(date.ToDateTime(slot.Start), slot.Minutes, settings) is not { } startUtc)
                {
                    continue;
                }
                planned.Add(new PlannedSlot(date, slot, court, team, startUtc, startUtc.AddMinutes(slot.Minutes)));
            }
        }
        return planned;
    }

    private async Task<(int Added, int LostDays)> AddBookingsAsync(List<PlannedSlot> planned, DateTimeOffset now, CancellationToken ct)
    {
        var staff = await db.Users.AsNoTracking()
            .Where(u => u.Email == DemoDataSeeder.AdminEmail || u.Email == DemoDataSeeder.CoachEmail)
            .Select(u => new { u.Id, u.Email })
            .ToDictionaryAsync(u => u.Email, u => u.Id, ct);
        if (!staff.TryGetValue(DemoDataSeeder.AdminEmail, out var adminId) || !staff.TryGetValue(DemoDataSeeder.CoachEmail, out var coachId))
        {
            return (0, 0);
        }

        var ids = planned.ConvertAll(p => DemoScheduleTemplate.BookingId(p.Date, p.Slot));
        var existing = (await db.Bookings.Where(b => ids.Contains(b.Id)).Select(b => b.Id).ToListAsync(ct)).ToHashSet();
        var missing = planned.Where(p => !existing.Contains(DemoScheduleTemplate.BookingId(p.Date, p.Slot))).ToList();
        if (missing.Count == 0)
        {
            return (0, 0);
        }

        var taken = await LoadTakenAsync(missing, ct);
        var settings = await db.HallSettings.AsNoTracking().SingleAsync(ct);
        var (added, lostDays) = (0, 0);

        // One transaction per day, so a lost race costs one day of this run and not the whole schedule.
        foreach (var day in missing.GroupBy(p => p.Date))
        {
            var addedToday = 0;
            foreach (var slot in day.Where(p => !taken.Exists(t => Clashes(t, p))))
            {
                AddBooking(slot, settings, adminId, coachId, now);
                addedToday++;
            }
            if (addedToday == 0)
            {
                continue;
            }
            if (await TrySaveAsync(day.Key, ct))
            {
                added += addedToday;
            }
            else
            {
                lostDays++;
            }
        }
        return (added, lostDays);
    }

    /// <summary>Active bookings (of anyone) on these courts or teams, and events the teams have without a booking, such as games.</summary>
    private async Task<List<Taken>> LoadTakenAsync(List<PlannedSlot> slots, CancellationToken ct)
    {
        var from = slots.Min(s => s.StartUtc);
        var to = slots.Max(s => s.EndUtc);
        var courtIds = slots.Select(s => s.Court.Id).Distinct().ToList();
        var teamIds = slots.Where(s => s.Team is not null).Select(s => s.Team!.Id).Distinct().ToList();

        var taken = await db.Bookings.AsNoTracking()
            .Where(b => b.Status != BookingStatus.Cancelled && b.StartUtc < to && b.EndUtc > from
                && (courtIds.Contains(b.CourtId) || (b.TeamId != null && teamIds.Contains(b.TeamId.Value))))
            .Select(b => new Taken(b.CourtId, b.Area, b.TeamId, b.StartUtc, b.EndUtc))
            .ToListAsync(ct);
        taken.AddRange(await db.TeamEvents.AsNoTracking()
            .Where(e => !e.IsCancelled && e.BookingId == null && teamIds.Contains(e.TeamId) && e.StartUtc < to && e.EndUtc > from)
            .Select(e => new Taken(null, CourtArea.Full, e.TeamId, e.StartUtc, e.EndUtc))
            .ToListAsync(ct));
        return taken;
    }

    /// <summary>The same place at the same time, or the same team in two places. The template itself never clashes with itself.</summary>
    private static bool Clashes(Taken taken, PlannedSlot slot) =>
        taken.StartUtc < slot.EndUtc && slot.StartUtc < taken.EndUtc
        && ((taken.CourtId == slot.Court.Id && CourtAreas.Overlap(taken.Area, slot.Slot.Area))
            || (slot.Team is not null && taken.TeamId == slot.Team.Id));

    private void AddBooking(PlannedSlot planned, HallSettings settings, Guid adminId, Guid coachId, DateTimeOffset now)
    {
        var (date, slot, court, team, startUtc, endUtc) = planned;
        var bookedBy = team is null ? adminId : coachId;
        // Booked a week ahead, or just now for the days further out: never a time in the future.
        var createdAt = Earlier(now, startUtc.AddDays(-7));
        var booking = new Booking
        {
            Id = DemoScheduleTemplate.BookingId(date, slot),
            CourtId = court.Id,
            Area = slot.Area,
            TeamId = team?.Id,
            BookedByUserId = bookedBy,
            StartUtc = startUtc,
            EndUtc = endUtc,
            // The app leaves a booking Confirmed after it ends too.
            Status = BookingStatus.Confirmed,
            Price = calculator.CalculatePrice(court, settings, date.ToDateTime(slot.Start), slot.Minutes, slot.Area),
            // Text the client can show in English (frontend dataText.ts), the same as the seeder's.
            Notes = team is null ? DemoDataSeeder.PrivateBookingNote : DemoDataSeeder.TeamBookingNote,
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };
        db.Bookings.Add(booking);

        if (team is not null)
        {
            db.TeamEvents.Add(new TeamEvent
            {
                Id = DemoScheduleTemplate.EventId(date, slot),
                TeamId = team.Id,
                BookingId = booking.Id,
                Type = TeamEventType.Practice,
                Title = DemoDataSeeder.PracticeTitle,
                StartUtc = startUtc,
                EndUtc = endUtc,
                Location = court.Name,
                CreatedByUserId = coachId,
                CreatedAt = createdAt,
            });
        }

        // Upcoming bookings are paid in advance at the same rate: the debts report lists every unpaid confirmed booking,
        // not only the ones that ended, so two unpaid weeks would bury it.
        if (booking.Price > 0 && DemoScheduleTemplate.IsPaid(booking.Id))
        {
            db.Payments.Add(new Payment
            {
                Id = DemoScheduleTemplate.PaymentId(date, slot),
                BookingId = booking.Id,
                Amount = booking.Price,
                Method = DemoScheduleTemplate.MethodFor(booking.Id),
                PaidAt = Earlier(now, endUtc),
                RecordedByUserId = adminId,
            });
        }
    }

    /// <summary>
    /// Answers for practices that started, or start soon. Runs over existing events too, because a practice that was far
    /// ahead in an earlier run comes closer. Only the seeded, fictional players without a login get one: the demo player
    /// must always find something to answer, and a real person's answer must be their own.
    /// </summary>
    private async Task<(int Added, bool Lost)> AddAnswersAsync(List<PlannedSlot> planned, DateTimeOffset now, CancellationToken ct)
    {
        var startsById = planned
            .Where(p => p.Team is not null && p.StartUtc < now.AddDays(DemoScheduleTemplate.AnswerDaysAhead))
            .ToDictionary(p => DemoScheduleTemplate.EventId(p.Date, p.Slot), p => p.StartUtc);
        var eventIds = startsById.Keys.ToList();
        var events = await db.TeamEvents.AsNoTracking()
            .Where(e => eventIds.Contains(e.Id) && !e.IsCancelled)
            .Select(e => new { e.Id, e.TeamId, e.StartUtc, Answered = e.Rsvps.Select(r => r.PlayerId).ToList() })
            .ToListAsync(ct);
        var teamIds = events.Select(e => e.TeamId).Distinct().ToList();
        var members = (await db.TeamMembers.AsNoTracking()
            .Where(m => teamIds.Contains(m.TeamId) && m.Player!.UserId == null)
            .Select(m => new { m.TeamId, m.PlayerId, m.JoinedAt, m.Player!.FullName, m.Player.PhoneE164 })
            .ToListAsync(ct))
            .FindAll(m => DemoDataSeeder.IsDemoPlayer(m.FullName, m.PhoneE164));

        var added = 0;
        // A practice someone moved is theirs now, and its answers were cleared on purpose.
        foreach (var e in events.Where(e => e.StartUtc == startsById[e.Id]))
        {
            // The RSVP report ignores events before a player joined, so they get no answer to those either.
            foreach (var m in members.Where(m => m.TeamId == e.TeamId && m.JoinedAt < e.StartUtc && !e.Answered.Contains(m.PlayerId)))
            {
                if (DemoScheduleTemplate.AnswerFor(e.Id, m.PlayerId, hasStarted: e.StartUtc <= now) is not { } status)
                {
                    continue;
                }
                var respondedAt = Earlier(now, e.StartUtc - DemoScheduleTemplate.AnswerLeadTime(e.Id, m.PlayerId));
                db.EventRsvps.Add(new EventRsvp
                {
                    EventId = e.Id,
                    PlayerId = m.PlayerId,
                    Status = status,
                    RespondedAt = respondedAt < m.JoinedAt ? m.JoinedAt : respondedAt,
                });
                added++;
            }
        }

        if (added == 0)
        {
            return (0, false);
        }
        return await TrySaveAsync(null, ct) ? (added, false) : (0, true);
    }

    /// <summary>
    /// Saves through the unit of work, which queues behind other booking writes on the same courts. False when someone
    /// else took a slot (or added the same row) in the meantime; the next run plans that day again.
    /// </summary>
    private async Task<bool> TrySaveAsync(DateOnly? day, CancellationToken ct)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }
        catch (Exception ex) when (ex is BookingConflictException or ConflictException)
        {
            LogLostRace(logger, day, ex);
            return false;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private static DateTimeOffset Earlier(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo schedule: lost a race for {Day}; will retry on the next run")]
    private static partial void LogLostRace(ILogger logger, DateOnly? day, Exception exception);
}
