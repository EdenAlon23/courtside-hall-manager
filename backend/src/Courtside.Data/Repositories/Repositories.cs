using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Courtside.Data.Repositories;

internal sealed class UserRepository(CourtsideDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public async Task<User?> GetByIdForUpdateAsync(Guid id, CancellationToken ct)
    {
        // Locks the row for the rest of the ambient transaction; the plain tracked read afterwards then sees
        // whatever is currently committed (blocking until a concurrent writer on the same row finishes).
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "Users" WHERE "Id" = {id} FOR UPDATE""", ct);
        return await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
    }

    public async Task<(bool IsActive, UserRole Role)?> LockBookerAsync(Guid id, CancellationToken ct)
    {
        // NO KEY: an insert that refers to this user (a foreign key check) doesn't wait for it. A plain FOR UPDATE would
        // deadlock with the same person's team booking, which holds the court when it gets to that check.
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "Users" WHERE "Id" = {id} FOR NO KEY UPDATE""", ct);
        return await GetAuthStateAsync(id, ct);
    }

    // Any constant that no other advisory lock uses; the booking locks have two keys, so they never collide with it.
    private const long AdminChangesLockKey = 0x0C0B_0002;

    public Task LockAdminChangesAsync(CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({AdminChangesLockKey})", ct);

    public Task<bool> AnyOtherHallAdminAsync(Guid userId, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Id != userId && u.IsActive && u.Role == UserRole.Admin && !u.Email.EndsWith(User.SharedDemoDomain), ct);

    public async Task<(bool IsActive, Core.Enums.UserRole Role)?> GetAuthStateAsync(Guid id, CancellationToken ct)
    {
        var state = await db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new { u.IsActive, u.Role })
            .FirstOrDefaultAsync(ct);
        return state is null ? null : (state.IsActive, state.Role);
    }

    public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Email == normalizedEmail, ct);

    public async Task<(IReadOnlyList<User> Items, int Total)> SearchAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        // A deleted account is an anonymous row that only keeps old bookings linked; there is nothing to administer.
        var query = db.Users.AsNoTracking().Where(u => u.DeletedAt == null);
        if (!string.IsNullOrEmpty(search))
        {
            // ILike is translated to a parameterized ILIKE; the pattern is escaped so % and _ in input are literals.
            var pattern = $"%{EscapeLike(search)}%";
            query = query.Where(u => EF.Functions.ILike(u.FullName, pattern, "\\") || EF.Functions.ILike(u.Email, pattern, "\\"));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(u => u.FullName).ThenBy(u => u.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public async Task<IReadOnlyList<User>> ListStaffAsync(bool demoOnly, CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(u => u.IsActive && (u.Role == UserRole.Coach || u.Role == UserRole.Admin))
            .Where(u => !demoOnly || u.Email.EndsWith(User.SharedDemoDomain))
            .OrderBy(u => u.FullName)
            .ToListAsync(ct);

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

    public async Task<bool> TryRotateAsync(Guid tokenId, Guid replacementId, DateTimeOffset now, CancellationToken ct) =>
        await db.RefreshTokens
            .Where(t => t.Id == tokenId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.ReplacedByTokenId, replacementId), ct) == 1;

    public Task<bool> WasRotatedAsync(Guid tokenId, CancellationToken ct) =>
        db.RefreshTokens.AsNoTracking().AnyAsync(t => t.Id == tokenId && t.ReplacedByTokenId != null, ct);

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

internal sealed class TeamRepository(CourtsideDbContext db) : ITeamRepository
{
    public Task<Team?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Teams.Include(t => t.Coach).FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task LockAsync(Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "Teams" WHERE "Id" = {id} FOR UPDATE""", ct);

    public Task<bool> AnyActiveForCoachAsync(Guid coachUserId, CancellationToken ct) =>
        db.Teams.AnyAsync(t => t.CoachUserId == coachUserId && t.IsActive, ct);

    public async Task<IReadOnlyList<Team>> ListActiveAsync(Guid? coachUserId, bool demoOnly, CancellationToken ct) =>
        await db.Teams.AsNoTracking().Include(t => t.Coach)
            .Where(t => t.IsActive && (coachUserId == null || t.CoachUserId == coachUserId))
            .Where(t => !demoOnly || t.Coach!.Email.EndsWith(User.SharedDemoDomain))
            .OrderBy(t => t.Name)
            .ToListAsync(ct);

    public Task<int> CountActiveForCoachAsync(Guid coachUserId, CancellationToken ct) =>
        db.Teams.CountAsync(t => t.IsActive && t.CoachUserId == coachUserId, ct);

    public async Task<IReadOnlyList<Team>> ListAsync(bool includeInactive, Guid? coachUserId, Guid? memberUserId, bool demoOnly, CancellationToken ct) =>
        await db.Teams.AsNoTracking().Include(t => t.Coach)
            .Where(t => includeInactive || t.IsActive)
            .Where(t => coachUserId == null || t.CoachUserId == coachUserId)
            .Where(t => memberUserId == null || db.TeamMembers.Any(m => m.TeamId == t.Id && m.Player!.UserId == memberUserId))
            .Where(t => !demoOnly || t.Coach!.Email.EndsWith(User.SharedDemoDomain))
            .OrderBy(t => t.Name)
            .ToListAsync(ct);

    public async Task<Dictionary<Guid, int>> CountMembersAsync(IReadOnlyCollection<Guid> teamIds, CancellationToken ct) =>
        await db.TeamMembers.Where(m => teamIds.Contains(m.TeamId))
            .GroupBy(m => m.TeamId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken ct) =>
        db.Teams.AnyAsync(t => t.Name == name && (excludeId == null || t.Id != excludeId), ct);

    public void Add(Team team) => db.Teams.Add(team);

    public Task<TeamImage?> GetImageAsync(Guid teamId, CancellationToken ct) =>
        db.TeamImages.FirstOrDefaultAsync(i => i.TeamId == teamId, ct);

    public void AddImage(TeamImage image) => db.TeamImages.Add(image);

    public void RemoveImage(TeamImage image) => db.TeamImages.Remove(image);
}

internal sealed class BookingRepository(CourtsideDbContext db) : IBookingRepository
{
    public Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Bookings
            .Include(b => b.Court).Include(b => b.Team!.Coach).Include(b => b.BookedBy).Include(b => b.Payments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Id == id, ct);

    public async Task<IReadOnlyList<Booking>> ListAsync(BookingQuery query, CancellationToken ct)
    {
        return await Filter(WithDetails(db.Bookings.AsNoTracking()), query)
            .OrderBy(b => b.StartUtc).ThenBy(b => b.Court!.SortOrder)
            .ToListAsync(ct);
    }

    public Task<int> CountActiveStartingAsync(BookingQuery query, CancellationToken ct) =>
        Filter(db.Bookings, query)
            .CountAsync(b => b.StartUtc > query.FromUtc && (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed), ct);

    public Task<int> CountUpcomingPrivateAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken ct) =>
        UpcomingPrivate(userId, nowUtc).CountAsync(ct);

    public async Task<IReadOnlyList<Booking>> ListUpcomingPrivateForUpdateAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken ct)
    {
        // Lock first, read after: the read then sees what a move or a cancellation that was still running has committed.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "Bookings" WHERE "BookedByUserId" = {userId} AND "TeamId" IS NULL AND "StartUtc" > {nowUtc} ORDER BY "Id" FOR UPDATE""", ct);
        return await UpcomingPrivate(userId, nowUtc).ToListAsync(ct);
    }

    private IQueryable<Booking> UpcomingPrivate(Guid userId, DateTimeOffset nowUtc) =>
        db.Bookings.Where(b => b.TeamId == null && b.BookedByUserId == userId && b.StartUtc > nowUtc
            && (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed));

    public Task<int> CountPendingAsync(DateTimeOffset nowUtc, CancellationToken ct) =>
        db.Bookings.CountAsync(b => b.Status == BookingStatus.Pending && b.StartUtc > nowUtc, ct);

    private static IQueryable<Booking> Filter(IQueryable<Booking> source, BookingQuery query)
    {
        var bookings = source.Where(b => b.StartUtc < query.ToUtc && b.EndUtc > query.FromUtc);

        if (query.CourtId is { } courtId)
        {
            bookings = bookings.Where(b => b.CourtId == courtId);
        }
        if (query.TeamId is { } teamId)
        {
            bookings = bookings.Where(b => b.TeamId == teamId);
        }
        if (query.VisibleToUserId is { } userId)
        {
            // BR-05, the same rule as BookingMappings.CanManage: a team's booking belongs to its current coach, whoever made it.
            bookings = query.IncludeCoachedTeams
                ? bookings.Where(b => b.TeamId == null ? b.BookedByUserId == userId : b.Team!.CoachUserId == userId)
                : bookings.Where(b => b.TeamId == null && b.BookedByUserId == userId);
        }

        return bookings;
    }

    public async Task<IReadOnlyList<BusyRangeDto>> GetBusyRangesAsync(
        IReadOnlyCollection<Guid> courtIds, DateTimeOffset fromUtc, DateTimeOffset toUtc, Guid? excludeBookingId, CancellationToken ct) =>
        await db.Bookings.AsNoTracking()
            .Where(b => courtIds.Contains(b.CourtId)
                && b.Status != BookingStatus.Cancelled
                && b.StartUtc < toUtc && b.EndUtc > fromUtc
                && (excludeBookingId == null || b.Id != excludeBookingId))
            .OrderBy(b => b.StartUtc)
            .Select(b => new BusyRangeDto(b.CourtId, b.StartUtc, b.EndUtc, b.Area))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<BusyRangeDto>> ListForUtilizationAsync(
        IReadOnlyCollection<Guid> courtIds, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct) =>
        await db.Bookings.AsNoTracking()
            .Where(b => courtIds.Contains(b.CourtId)
                && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Completed)
                && b.StartUtc < toUtc && b.EndUtc > fromUtc)
            .Select(b => new BusyRangeDto(b.CourtId, b.StartUtc, b.EndUtc, b.Area))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Booking>> ListWithOutstandingBalanceAsync(CancellationToken ct) =>
        await WithDetails(db.Bookings.AsNoTracking())
            .Where(b => b.Status == BookingStatus.Confirmed
                || b.Status == BookingStatus.Completed
                || (b.Status == BookingStatus.Cancelled && b.IsLateCancellation))
            .Where(b => b.Price > b.Payments.Sum(p => p.Amount))
            .OrderBy(b => b.StartUtc)
            .ToListAsync(ct);

    public Task<bool> AnyForCourtAsync(Guid courtId, CancellationToken ct) =>
        db.Bookings.AnyAsync(b => b.CourtId == courtId, ct);

    public Task<bool> AnyUpcomingHalfBookingsAsync(Guid courtId, DateTimeOffset nowUtc, CancellationToken ct) =>
        db.Bookings.AnyAsync(b => b.CourtId == courtId && b.Area != Core.Enums.CourtArea.Full
            && b.Status != Core.Enums.BookingStatus.Cancelled && b.EndUtc > nowUtc, ct);

    public Task LockCourtsAsync(IReadOnlyCollection<Guid> courtIds, CancellationToken ct) => CourtLocks.AcquireAsync(db, courtIds, ct);

    public void Add(Booking booking) => db.Bookings.Add(booking);

    public void AddSeries(RecurringSeries series) => db.RecurringSeries.Add(series);

    public void AddPayment(Payment payment) => db.Payments.Add(payment);

    private static IQueryable<Booking> WithDetails(IQueryable<Booking> query) =>
        query.Include(b => b.Court).Include(b => b.Team!.Coach).Include(b => b.BookedBy).Include(b => b.Payments).AsSplitQuery();
}

internal sealed class UnitOfWork(CourtsideDbContext db) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken ct) => RunWithTranslatedExceptionsAsync(async () =>
    {
        var courtIds = CourtsWithBookingWrites();
        if (courtIds.Count == 0)
        {
            await db.SaveChangesAsync(ct);
        }
        else
        {
            await SaveBookingWritesSeriallyAsync(courtIds, ct);
        }
    });

    /// <summary>
    /// Same retrying-execution-strategy-plus-explicit-transaction shape as <see cref="SaveBookingWritesSeriallyAsync"/>,
    /// generalized for callers (user administration: role/status changes, connecting and disconnecting a card) that
    /// need their own reads, row locks and writes to land in one transaction together with their audit entries,
    /// instead of each repository call committing on its own.
    /// </summary>
    public Task ExecuteSeriallyAsync(Func<CancellationToken, Task> operation, CancellationToken ct) => RunWithTranslatedExceptionsAsync(async () =>
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            // A retry re-runs `operation` from scratch (it re-acquires locks and re-reads), so any change it queued
            // in a failed attempt must not linger into the next one.
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await operation(ct);
            await db.SaveChangesAsync(acceptAllChangesOnSuccess: false, ct);
            await transaction.CommitAsync(ct);
        });
        db.ChangeTracker.AcceptAllChanges();
    });

    private async Task RunWithTranslatedExceptionsAsync(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique)
        {
            // Last line of defence for races on unique business keys (team name, jersey number); services pre-check for friendly messages.
            DetachFailedEntries(ex);
            throw new ConflictException(unique.ConstraintName switch
            {
                "IX_Teams_Name" => "A team with this name already exists.",
                "IX_TeamMembers_TeamId_JerseyNumber" => "This jersey number is already taken in the team.",
                "PK_TeamMembers" => "The player is already on this team.",
                _ => "This item already exists.",
            });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
        {
            // A concurrent request won the race for the same slot: the exclusion constraint is the final arbiter of BR-01.
            DetachFailedEntries(ex);
            throw new BookingConflictException([], []);
        }
    }

    /// <summary>
    /// Concurrent inserts that collide on the GiST exclusion constraint wait on each other's uncommitted rows, and
    /// Postgres resolves that by aborting one of them as a deadlock (40P01), not as an exclusion violation. Under a burst
    /// of requests for the same slot the retry strategy then retries into new deadlocks until it gives up with a 500.
    /// Taking a per-court advisory lock first makes writers for the same court queue up instead: the first commits, the
    /// next one sees a committed row and gets a clean exclusion violation, which maps to 409.
    /// </summary>
    private async Task SaveBookingWritesSeriallyAsync(IReadOnlyList<Guid> courtIds, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await CourtLocks.AcquireAsync(db, courtIds, ct);
            await db.SaveChangesAsync(acceptAllChangesOnSuccess: false, ct);
            await transaction.CommitAsync(ct);
        });
        db.ChangeTracker.AcceptAllChanges();
    }

    private List<Guid> CourtsWithBookingWrites() =>
        db.ChangeTracker.Entries<Booking>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified)
            .SelectMany(e => e.State == EntityState.Modified
                ? new[] { e.Entity.CourtId, e.OriginalValues.GetValue<Guid>(nameof(Booking.CourtId)) }
                : new[] { e.Entity.CourtId })
            .Distinct()
            .ToList();

    private void DetachFailedEntries(DbUpdateException ex)
    {
        foreach (var entry in ex.Entries)
        {
            if (entry.Entity is Booking booking)
            {
                // A payment can't be tracked without its booking, so one added in the same save (the demo schedule) goes first.
                foreach (var payment in db.ChangeTracker.Entries<Payment>().Where(p => p.Entity.BookingId == booking.Id).ToList())
                {
                    payment.State = EntityState.Detached;
                }
            }
            entry.State = EntityState.Detached;
        }
    }
}
