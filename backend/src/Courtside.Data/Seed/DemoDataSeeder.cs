using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Security;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Courtside.Data.Seed;

/// <summary>
/// Fictional demo data so graders can log in immediately. Runs only when Demo:Enabled=true and is idempotent.
/// Passwords are public on purpose (README) and belong to demo accounts only.
/// </summary>
public sealed class DemoDataSeeder(CourtsideDbContext db, IPasswordHasher passwordHasher, IClock clock)
{
    public static readonly (string Email, string Password, string Name, UserRole Role, string Phone)[] DemoUsers =
    [
        ("admin@courtside.demo", "Demo!Admin2026", "מנהל האולם (דמו)", UserRole.Admin, "+972500000001"),
        ("coach@courtside.demo", "Demo!Coach2026", "מאיה המאמנת (דמו)", UserRole.Coach, "+972500000002"),
        ("player@courtside.demo", "Demo!Player2026", "עומר השחקן (דמו)", UserRole.Player, "+972500000003"),
    ];

    private static readonly (string Name, string Description, decimal Rate, decimal Peak, int Order)[] DemoCourts =
    [
        ("מגרש 1", "מגרש מלא, פרקט, 2 סלים מקצועיים", 180m, 220m, 1),
        ("מגרש 2", "מגרש מלא, פרקט", 180m, 220m, 2),
        ("מגרש 3", "חצי מגרש, מתאים לאימוני נוער", 100m, 130m, 3),
    ];

    private static readonly (string Name, string AgeGroup, string Color)[] DemoTeams =
    [
        ("הפועל נוער (דמו)", "U16", "#F97316"),
        ("מכבי בוגרים (דמו)", "בוגרים", "#2563EB"),
    ];

    // (day offset from today, local start hour, hours, court index, team index or -1 for a private admin booking, paid amount)
    private static readonly (int DayOffset, int StartHour, int Hours, int Court, int Team, decimal Paid)[] DemoBookings =
    [
        (-1, 18, 2, 0, 0, 0m),
        (1, 18, 2, 0, 0, 0m),
        (1, 20, 1, 1, 1, 220m),
        (2, 19, 2, 1, 0, 200m),
        (3, 8, 2, 2, -1, 0m),
        (5, 20, 2, 0, 1, 0m),
    ];

    public async Task SeedAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;

        foreach (var (email, password, name, role, phone) in DemoUsers)
        {
            if (!await db.Users.AnyAsync(u => u.Email == email, ct))
            {
                db.Users.Add(new User
                {
                    Id = Guid.CreateVersion7(),
                    FullName = name,
                    Email = email,
                    PhoneE164 = phone,
                    PasswordHash = passwordHasher.Hash(password),
                    Role = role,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }
        }

        if (!await db.Courts.AnyAsync(ct))
        {
            foreach (var (name, description, rate, peak, order) in DemoCourts)
            {
                db.Courts.Add(new Court
                {
                    Id = Guid.CreateVersion7(),
                    Name = name,
                    Description = description,
                    HourlyRate = rate,
                    PeakHourlyRate = peak,
                    SortOrder = order,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }
        }

        await db.SaveChangesAsync(ct);
        await SeedTeamsAndBookingsAsync(now, ct);
    }

    /// <summary>A few teams and bookings around "today" so the calendar and the debt report are not empty on first visit.</summary>
    private async Task SeedTeamsAndBookingsAsync(DateTimeOffset now, CancellationToken ct)
    {
        var coach = await db.Users.SingleAsync(u => u.Email == "coach@courtside.demo", ct);
        var admin = await db.Users.SingleAsync(u => u.Email == "admin@courtside.demo", ct);

        if (!await db.Teams.AnyAsync(ct))
        {
            foreach (var (name, ageGroup, color) in DemoTeams)
            {
                db.Teams.Add(new Team { Id = Guid.CreateVersion7(), Name = name, AgeGroup = ageGroup, Color = color, CoachUserId = coach.Id, CreatedAt = now });
            }
            await db.SaveChangesAsync(ct);
        }

        if (await db.Bookings.AnyAsync(ct))
        {
            return;
        }

        // Match the seeded demo courts by name, so courts an admin added later never receive demo bookings.
        var demoCourtNames = DemoCourts.Select(c => c.Name).ToArray();
        var courts = await db.Courts.Where(c => demoCourtNames.Contains(c.Name)).OrderBy(c => c.SortOrder).ToListAsync(ct);
        var teams = await db.Teams.OrderBy(t => t.CreatedAt).ThenBy(t => t.Name).ToListAsync(ct);
        var settings = await db.HallSettings.SingleAsync(ct);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, clock.HallTimeZone).DateTime);

        foreach (var (dayOffset, startHour, hours, courtIndex, teamIndex, paid) in DemoBookings)
        {
            if (courtIndex >= courts.Count || teamIndex >= teams.Count)
            {
                continue;
            }
            var court = courts[courtIndex];
            var team = teamIndex >= 0 ? teams[teamIndex] : null;
            var startLocal = today.AddDays(dayOffset).ToDateTime(new TimeOnly(startHour, 0));
            var startUtc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(startLocal, clock.HallTimeZone), TimeSpan.Zero);
            var isPeak = settings.PeakStart is { } peak && startHour >= peak.Hour;
            var booking = new Booking
            {
                Id = Guid.CreateVersion7(),
                CourtId = court.Id,
                TeamId = team?.Id,
                BookedByUserId = team is null ? admin.Id : coach.Id,
                StartUtc = startUtc,
                EndUtc = startUtc.AddHours(hours),
                Status = BookingStatus.Confirmed,
                Price = hours * (isPeak ? court.PeakHourlyRate ?? court.HourlyRate : court.HourlyRate),
                Notes = team is null ? "אירוע פרטי (דמו)" : "אימון קבוצתי",
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.Bookings.Add(booking);
            if (paid > 0)
            {
                db.Payments.Add(new Payment
                {
                    Id = Guid.CreateVersion7(),
                    BookingId = booking.Id,
                    Amount = paid,
                    Method = PaymentMethod.Bit,
                    PaidAt = now,
                    RecordedByUserId = admin.Id,
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
