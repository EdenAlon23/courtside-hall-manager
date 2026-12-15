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
    }
}
