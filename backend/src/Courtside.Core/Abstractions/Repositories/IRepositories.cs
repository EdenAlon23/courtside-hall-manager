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
