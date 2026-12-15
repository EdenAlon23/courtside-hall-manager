using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Entities;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Courtside.Data.Repositories;

internal sealed class UserRepository(CourtsideDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Email == normalizedEmail, ct);

    public async Task<(IReadOnlyList<User> Items, int Total)> SearchAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrEmpty(search))
        {
            // ILike is translated to a parameterized ILIKE; the pattern is escaped so % and _ in input are literals.
            var pattern = $"%{EscapeLike(search)}%";
            query = query.Where(u => EF.Functions.ILike(u.FullName, pattern, "\\") || EF.Functions.ILike(u.Email, pattern, "\\"));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(u => u.FullName).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public void Add(User user) => db.Users.Add(user);

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
}

internal sealed class RefreshTokenRepository(CourtsideDbContext db) : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct) =>
        db.RefreshTokens.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);

    public void Add(RefreshToken token) => db.RefreshTokens.Add(token);
}

internal sealed class CourtRepository(CourtsideDbContext db) : ICourtRepository
{
    public async Task<IReadOnlyList<Court>> ListAsync(bool includeInactive, CancellationToken ct) =>
        await db.Courts.AsNoTracking()
            .Where(c => includeInactive || c.IsActive)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .ToListAsync(ct);

    public Task<Court?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Courts.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken ct) =>
        db.Courts.AnyAsync(c => c.Name == name && (excludeId == null || c.Id != excludeId), ct);

    public void Add(Court court) => db.Courts.Add(court);

    public void Remove(Court court) => db.Courts.Remove(court);
}

internal sealed class HallSettingsRepository(CourtsideDbContext db) : IHallSettingsRepository
{
    public Task<HallSettings> GetAsync(CancellationToken ct) =>
        db.HallSettings.SingleAsync(s => s.Id == HallSettings.SingletonId, ct);
}

internal sealed class UnitOfWork(CourtsideDbContext db) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
