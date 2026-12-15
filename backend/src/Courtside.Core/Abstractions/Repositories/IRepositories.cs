using Courtside.Core.Dtos;
using Courtside.Core.Entities;

namespace Courtside.Core.Abstractions.Repositories;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct);
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct);
    Task<(IReadOnlyList<User> Items, int Total)> SearchAsync(string? search, int page, int pageSize, CancellationToken ct);
    void Add(User user);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct);
    Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct);
    void Add(RefreshToken token);
}

public interface ICourtRepository
{
    Task<IReadOnlyList<Court>> ListAsync(bool includeInactive, CancellationToken ct);
    Task<Court?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken ct);
    void Add(Court court);
    void Remove(Court court);
}

public interface IHallSettingsRepository
{
    Task<HallSettings> GetAsync(CancellationToken ct);
}

/// <summary>Commits all tracked changes from the repositories in one transaction.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken ct);
}

public sealed record BookingQuery(DateTimeOffset FromUtc, DateTimeOffset ToUtc, Guid? CourtId, Guid? TeamId, Guid? VisibleToCoachId);

public interface IBookingRepository
{
    /// <summary>Loads a booking with court, team, booker and payments, tracked for updates.</summary>
    Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<Booking>> ListAsync(BookingQuery query, CancellationToken ct);

    /// <summary>Active (non-cancelled) bookings that overlap [fromUtc, toUtc) on the given courts. Optionally ignores one booking (when moving it).</summary>
    Task<IReadOnlyList<BusyRangeDto>> GetBusyRangesAsync(IReadOnlyCollection<Guid> courtIds, DateTimeOffset fromUtc, DateTimeOffset toUtc, Guid? excludeBookingId, CancellationToken ct);

    Task<IReadOnlyList<Booking>> ListWithOutstandingBalanceAsync(CancellationToken ct);

    Task<bool> AnyForCourtAsync(Guid courtId, CancellationToken ct);

    void Add(Booking booking);
    void AddSeries(RecurringSeries series);
    void AddPayment(Payment payment);
}

public interface ITeamRepository
{
    Task<Team?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Team>> ListActiveAsync(Guid? coachUserId, CancellationToken ct);
}
