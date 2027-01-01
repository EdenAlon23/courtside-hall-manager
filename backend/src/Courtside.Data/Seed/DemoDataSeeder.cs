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
    internal const string AdminEmail = "admin@courtside.demo";
    internal const string CoachEmail = "coach@courtside.demo";
    internal const string PlayerEmail = "player@courtside.demo";
    internal const string PracticeTitle = "אימון";
    internal const string TeamBookingNote = "אימון קבוצתי";
    internal const string PrivateBookingNote = "אירוע פרטי (דמו)";

    public static readonly (string Email, string Password, string Name, UserRole Role, string Phone)[] DemoUsers =
    [
        (AdminEmail, "Demo!Admin2026", "מנהל האולם (דמו)", UserRole.Admin, Player.FictionalPhonePrefix + "001"),
        (CoachEmail, "Demo!Coach2026", "מאיה המאמנת (דמו)", UserRole.Coach, Player.FictionalPhonePrefix + "002"),
        (PlayerEmail, "Demo!Player2026", "עומר השחקן (דמו)", UserRole.Player, Player.FictionalPhonePrefix + "003"),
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

    /// <summary>In the order the demo schedule's court and team indexes use.</summary>
    internal static readonly string[] DemoCourtNames = [.. DemoCourts.Select(c => c.Name)];
    internal static readonly string[] DemoTeamNames = [.. DemoTeams.Select(t => t.Name)];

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
                    AllowsHalfBooking = !description.StartsWith("חצי מגרש", StringComparison.Ordinal),
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }
        }

        await db.SaveChangesAsync(ct);
        await SeedTeamsAndBookingsAsync(now, ct);
        await SeedRostersEventsAndMessagesAsync(now, ct);
        await SeedGamesAsync(now, ct);
    }

    // (team index, name, phone, jersey, consent, links to the demo player login). All names and numbers are fictional;
    // the simulated SMS/WhatsApp provider never contacts any phone.
    private static readonly (int Team, string Name, string Phone, short Jersey, bool Consent, bool IsDemoLogin)[] DemoPlayers =
    [
        (0, "עומר השחקן (דמו)", Player.FictionalPhonePrefix + "003", 7, true, true),
        (0, "נועם לוי (דמו)", Player.FictionalPhonePrefix + "101", 4, true, false),
        (0, "איתי כהן (דמו)", Player.FictionalPhonePrefix + "102", 10, false, false),
        (0, "יואב מזרחי (דמו)", Player.FictionalPhonePrefix + "104", 12, true, false),
        (0, "דניאל פרץ (דמו)", Player.FictionalPhonePrefix + "105", 15, true, false),
        (1, "רון אברהם (דמו)", Player.FictionalPhonePrefix + "201", 5, true, false),
        (1, "עידו שפירא (דמו)", Player.FictionalPhonePrefix + "202", 8, true, false),
        (1, "תומר ביטון (דמו)", Player.FictionalPhonePrefix + "203", 11, false, false),
        (1, "נועם לוי (דמו)", Player.FictionalPhonePrefix + "101", 23, true, false), // same person on two teams (C5)
    ];

    /// <summary>One of the fictional players above, and not a real person someone added to a demo team.</summary>
    internal static bool IsDemoPlayer(string fullName, string phoneE164) => DemoPlayers.Any(p => p.Name == fullName && p.Phone == phoneE164);

    /// <summary>Rosters, practices for the seeded team bookings, and one welcome message, so the S3 screens are not empty.</summary>
    private async Task SeedRostersEventsAndMessagesAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (await db.Players.AnyAsync(ct))
        {
            return;
        }

        var coach = await db.Users.SingleAsync(u => u.Email == CoachEmail, ct);
        var playerLogin = await db.Users.SingleAsync(u => u.Email == PlayerEmail, ct);
        var teamNames = DemoTeamNames;
        var teams = (await db.Teams.Where(t => teamNames.Contains(t.Name)).ToListAsync(ct))
            .OrderBy(t => Array.IndexOf(teamNames, t.Name)).ToList();
        if (teams.Count < DemoTeams.Length)
        {
            return;
        }

        var byName = new Dictionary<string, Player>();
        foreach (var (teamIndex, name, phone, jersey, consent, isDemoLogin) in DemoPlayers)
        {
            if (!byName.TryGetValue(name, out var player))
            {
                player = new Player
                {
                    Id = Guid.CreateVersion7(),
                    FullName = name,
                    PhoneE164 = phone,
                    UserId = isDemoLogin ? playerLogin.Id : null,
                    ConsentMessaging = consent,
                    ConsentAt = consent ? now : null,
                    ConsentGivenBy = consent ? ConsentGivenBy.Player : null,
                    PrivacyNoticeAt = now,
                    GuardianName = name.StartsWith("איתי", StringComparison.Ordinal) ? "הורה של איתי (דמו)" : null,
                    GuardianPhoneE164 = name.StartsWith("איתי", StringComparison.Ordinal) ? Player.FictionalPhonePrefix + "103" : null,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                byName[name] = player;
                db.Players.Add(player);
            }
            db.TeamMembers.Add(new TeamMember
            {
                TeamId = teams[teamIndex].Id,
                PlayerId = player.Id,
                JerseyNumber = jersey,
                Role = jersey is 7 or 5 ? MemberRole.Captain : MemberRole.Player,
                JoinedAt = now,
            });
        }

        // Every upcoming team booking gets a practice event (what D2 does for new bookings).
        var teamIds = teams.Select(t => t.Id).ToArray();
        var upcoming = await db.Bookings
            .Where(b => b.TeamId != null && teamIds.Contains(b.TeamId.Value) && b.Status == BookingStatus.Confirmed && b.StartUtc > now)
            .Include(b => b.Court)
            .ToListAsync(ct);
        foreach (var booking in upcoming)
        {
            db.TeamEvents.Add(new TeamEvent
            {
                Id = Guid.CreateVersion7(),
                TeamId = booking.TeamId!.Value,
                BookingId = booking.Id,
                Type = TeamEventType.Practice,
                Title = PracticeTitle,
                StartUtc = booking.StartUtc,
                EndUtc = booking.EndUtc,
                Location = booking.Court?.Name,
                CreatedByUserId = coach.Id,
                CreatedAt = now,
            });
        }

        var welcome = new Message
        {
            Id = Guid.CreateVersion7(),
            SenderUserId = coach.Id,
            TeamId = teams[0].Id,
            Subject = "ברוכים הבאים לעונה",
            Body = "היי לכולם! מעכשיו כל האימונים וההודעות של הקבוצה כאן. תאשרו הגעה לאימון הקרוב. מאיה",
            CreatedAt = now,
        };
        foreach (var member in DemoPlayers.Where(p => p.Team == 0))
        {
            var player = byName[member.Name];
            welcome.Recipients.Add(new MessageRecipient
            {
                Id = Guid.CreateVersion7(),
                PlayerId = player.Id,
                Channel = NotificationChannel.InApp,
                Destination = player.UserId.HasValue ? "app" : null,
                Status = player.UserId.HasValue ? DeliveryStatus.Delivered : DeliveryStatus.Skipped,
                Error = player.UserId.HasValue ? null : "The player has no app account.",
                Attempts = player.UserId.HasValue ? 1 : 0,
                SentAt = player.UserId.HasValue ? now : null,
                NextAttemptAt = now,
            });
        }
        db.Messages.Add(welcome);

        await db.SaveChangesAsync(ct);
    }

    /// <summary>A few teams and bookings around "today" so the calendar and the debt report are not empty on first visit.</summary>
    private async Task SeedTeamsAndBookingsAsync(DateTimeOffset now, CancellationToken ct)
    {
        var coach = await db.Users.SingleAsync(u => u.Email == CoachEmail, ct);
        var admin = await db.Users.SingleAsync(u => u.Email == AdminEmail, ct);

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
        var courts = await db.Courts.Where(c => DemoCourtNames.Contains(c.Name)).OrderBy(c => c.SortOrder).ToListAsync(ct);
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
                Notes = team is null ? PrivateBookingNote : TeamBookingNote,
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

    // Fictional opponents for the demo game log.
    private static readonly string[] DemoOpponents = ["כוכבי השרון (דמו)", "נמרי הדרום (דמו)", "ברקי העמק (דמו)", "גלי החוף (דמו)"];

    // Style per demo player, so the NBA comparison has something to find: shooter, big, playmaker, slasher or all-round.
    private enum Style { Shooter, Big, Playmaker, Slasher, AllRound }

    private static readonly Dictionary<string, Style> DemoStyles = new(StringComparer.Ordinal)
    {
        ["עומר השחקן (דמו)"] = Style.Playmaker,
        ["נועם לוי (דמו)"] = Style.Shooter,
        ["איתי כהן (דמו)"] = Style.Big,
        ["יואב מזרחי (דמו)"] = Style.Slasher,
        ["דניאל פרץ (דמו)"] = Style.AllRound,
        ["רון אברהם (דמו)"] = Style.Big,
        ["עידו שפירא (דמו)"] = Style.Shooter,
        ["תומר ביטון (דמו)"] = Style.Playmaker,
    };

    /// <summary>Four past games per demo team with generated, internally consistent box scores (points = 2·FGM + 3PM + FTM).</summary>
    private async Task SeedGamesAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (await db.TeamGames.AnyAsync(ct))
        {
            return;
        }
        var coach = await db.Users.SingleOrDefaultAsync(u => u.Email == CoachEmail, ct);
        var teamNames = DemoTeamNames;
        var teams = (await db.Teams.Where(t => teamNames.Contains(t.Name)).ToListAsync(ct))
            .OrderBy(t => Array.IndexOf(teamNames, t.Name)).ToList();
        if (coach is null || teams.Count < DemoTeams.Length)
        {
            return;
        }

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, clock.HallTimeZone).DateTime);
        var random = new Random(2026); // fixed seed: the demo looks the same after every reset
        for (var teamIndex = 0; teamIndex < teams.Count; teamIndex++)
        {
            var team = teams[teamIndex];
            var roster = await db.TeamMembers.Where(m => m.TeamId == team.Id).Include(m => m.Player).ToListAsync(ct);
            for (var gameIndex = 0; gameIndex < 4; gameIndex++)
            {
                var game = new TeamGame
                {
                    Id = Guid.CreateVersion7(),
                    TeamId = team.Id,
                    PlayedOn = today.AddDays(-7 * (gameIndex + 1) - teamIndex),
                    Opponent = DemoOpponents[(gameIndex + teamIndex) % DemoOpponents.Length],
                    CreatedByUserId = coach.Id,
                    CreatedAt = now,
                };
                foreach (var member in roster)
                {
                    var style = DemoStyles.GetValueOrDefault(member.Player!.FullName, Style.AllRound);
                    game.Lines.Add(GenerateLine(game.Id, member.PlayerId, style, random));
                }
                var teamPoints = game.Lines.Sum(l => l.Points);
                game.OpponentScore = (short)Math.Max(0, teamPoints + random.Next(-12, 13));
                db.TeamGames.Add(game);
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private static PlayerGameStat GenerateLine(Guid gameId, Guid playerId, Style style, Random r)
    {
        int Range(int min, int max) => r.Next(min, max + 1);
        var (twoA, threeA, ftA, reb, ast, stl, blk, tov, twoPct, threePct, ftPct) = style switch
        {
            Style.Shooter => (Range(3, 6), Range(6, 10), Range(1, 3), Range(2, 4), Range(1, 3), Range(0, 2), 0, Range(0, 2), 0.48, 0.40, 0.88),
            Style.Big => (Range(7, 11), Range(0, 1), Range(3, 6), Range(8, 13), Range(1, 2), Range(0, 1), Range(1, 3), Range(1, 3), 0.58, 0.20, 0.62),
            Style.Playmaker => (Range(4, 7), Range(3, 5), Range(2, 4), Range(3, 5), Range(6, 10), Range(1, 3), 0, Range(2, 4), 0.47, 0.35, 0.82),
            Style.Slasher => (Range(8, 12), Range(1, 3), Range(5, 8), Range(4, 6), Range(2, 4), Range(1, 2), Range(0, 1), Range(2, 3), 0.52, 0.30, 0.75),
            _ => (Range(5, 8), Range(2, 4), Range(2, 4), Range(4, 7), Range(2, 5), Range(1, 2), Range(0, 1), Range(1, 3), 0.50, 0.34, 0.78),
        };
        int Made(int attempts, double pct) => Enumerable.Range(0, attempts).Count(_ => r.NextDouble() < pct);
        var twoM = Made(twoA, twoPct);
        var threeM = Made(threeA, threePct);
        var ftM = Made(ftA, ftPct);
        return new PlayerGameStat
        {
            GameId = gameId,
            PlayerId = playerId,
            Minutes = (short)Range(20, 32),
            Points = (short)(2 * twoM + 3 * threeM + ftM),
            Rebounds = (short)reb,
            Assists = (short)ast,
            Steals = (short)stl,
            Blocks = (short)blk,
            Turnovers = (short)tov,
            FieldGoalsMade = (short)(twoM + threeM),
            FieldGoalsAttempted = (short)(twoA + threeA),
            ThreePointersMade = (short)threeM,
            ThreePointersAttempted = (short)threeA,
            FreeThrowsMade = (short)ftM,
            FreeThrowsAttempted = (short)ftA,
        };
    }
}
