using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Users;

public interface IUserService
{
    Task<PagedResult<AdminUserDto>> SearchAsync(string? search, int page, int pageSize, CancellationToken ct);
    Task<AdminUserDto> ChangeRoleAsync(Guid actorId, Guid userId, UserRole role, CancellationToken ct);
    Task<AdminUserDto> ChangeStatusAsync(Guid actorId, Guid userId, bool isActive, CancellationToken ct);

    /// <summary>Cards <paramref name="userId"/>'s account could be connected to (A4).</summary>
    Task<IReadOnlyList<PlayerCandidateDto>> GetPlayerCandidatesAsync(Guid userId, string? search, CancellationToken ct);

    Task<AdminUserDto> ConnectPlayerAsync(Guid actorId, Guid userId, ConnectPlayerRequest request, CancellationToken ct);

    /// <summary>No-op (still succeeds) when nothing was connected.</summary>
    Task DisconnectPlayerAsync(Guid actorId, Guid userId, CancellationToken ct);
}

internal sealed class UserService(
    IUserRepository users,
    IPlayerRepository players,
    IRefreshTokenRepository refreshTokens,
    IUnitOfWork unitOfWork,
    IAuditTrail audit,
    IClock clock,
    IValidator<ConnectPlayerRequest> connectValidator) : IUserService
{
    public const int MaxPageSize = 100;

    /// <summary>At most this many candidates (A4 contract).</summary>
    public const int MaxPlayerCandidates = 20;

    public async Task<PagedResult<AdminUserDto>> SearchAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var (items, total) = await users.SearchAsync(search?.Trim(), page, pageSize, ct);
        var connected = await players.GetByUserIdsAsync([.. items.Select(u => u.Id)], ct);
        return new PagedResult<AdminUserDto>([.. items.Select(u => u.ToAdminDto(connected.GetValueOrDefault(u.Id)))], page, pageSize, total);
    }

    public async Task<AdminUserDto> ChangeRoleAsync(Guid actorId, Guid userId, UserRole role, CancellationToken ct)
    {
        if (!Enum.IsDefined(role))
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["role"] = ["Unknown role."] });
        }

        if (actorId == userId)
        {
            // Prevents an admin from locking the hall out of administration by demoting themselves.
            throw new ConflictException("You cannot change your own role.");
        }

        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException(nameof(User), userId);
        EnsureNotSharedDemo(user);
        // Rule: changing the role away from Player also disconnects the card.
        var mustDisconnect = user.Role == UserRole.Player && role != UserRole.Player;
        user.Role = role;
        user.UpdatedAt = clock.UtcNow;
        // Existing access tokens carry the old role for up to 15 minutes; force re-login so the change applies now.
        await refreshTokens.RevokeAllForUserAsync(user.Id, clock.UtcNow, ct);
        audit.Record(AuditActions.RoleChanged, nameof(User), user.Id.ToString(), new { role = role.ToString() }, actorId);
        await unitOfWork.SaveChangesAsync(ct);

        var connectedPlayer = await players.GetByUserIdAsync(userId, ct);
        if (mustDisconnect && connectedPlayer is not null)
        {
            await players.DisconnectByUserIdAsync(userId, ct);
            await audit.RecordNowAsync(AuditActions.PlayerDisconnected, nameof(User), userId.ToString(), ct, new { playerId = connectedPlayer.Id, reason = "role-changed" }, actorId);
            connectedPlayer = null;
        }

        return user.ToAdminDto(connectedPlayer);
    }

    public async Task<AdminUserDto> ChangeStatusAsync(Guid actorId, Guid userId, bool isActive, CancellationToken ct)
    {
        if (actorId == userId && !isActive)
        {
            throw new ConflictException("You cannot deactivate your own account.");
        }

        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException(nameof(User), userId);
        EnsureNotSharedDemo(user);
        user.IsActive = isActive;
        user.UpdatedAt = clock.UtcNow;
        if (!isActive)
        {
            await refreshTokens.RevokeAllForUserAsync(user.Id, clock.UtcNow, ct);
        }
        audit.Record(AuditActions.StatusChanged, nameof(User), user.Id.ToString(), new { isActive }, actorId);
        await unitOfWork.SaveChangesAsync(ct);
        var connectedPlayer = await players.GetByUserIdAsync(userId, ct);
        return user.ToAdminDto(connectedPlayer);
    }

    public async Task<IReadOnlyList<PlayerCandidateDto>> GetPlayerCandidatesAsync(Guid userId, string? search, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException(nameof(User), userId);
        EnsureNotSharedDemo(user);
        EnsureIsPlayerAccount(user);

        var candidates = await players.SearchCandidatesAsync(search?.Trim(), user.PhoneE164, MaxPlayerCandidates, ct);
        return [.. candidates.Select(p => new PlayerCandidateDto(
            p.Id,
            p.FullName,
            PhoneNumbers.Mask(p.PhoneE164) ?? p.PhoneE164,
            [.. p.Memberships.Select(m => m.Team!.Name).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal)],
            user.PhoneE164 is not null && p.PhoneE164 == user.PhoneE164))];
    }

    public async Task<AdminUserDto> ConnectPlayerAsync(Guid actorId, Guid userId, ConnectPlayerRequest request, CancellationToken ct)
    {
        await connectValidator.EnsureValidAsync(request, ct);
        var playerId = request.PlayerId;

        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException(nameof(User), userId);
        EnsureNotSharedDemo(user);
        EnsureIsPlayerAccount(user);

        var player = await players.GetByIdAsync(playerId, ct);
        if (player is null || player.Memberships.Count == 0)
        {
            throw new NotFoundException(nameof(Player), playerId);
        }

        if (player.UserId == userId)
        {
            // The same connection again: no-op, 200.
            return user.ToAdminDto(player);
        }

        if (player.UserId is not null)
        {
            throw new ConflictException(ServerText.Localize(ServerText.CardAlreadyConnected));
        }

        var existing = await players.GetByUserIdAsync(userId, ct);
        if (existing is not null && existing.Id != playerId)
        {
            throw new ConflictException(ServerText.Localize(ServerText.AccountAlreadyConnected));
        }

        if (!await players.TryConnectUserAsync(playerId, userId, ct))
        {
            // Lost the race: a concurrent request connected this card (or this account) a moment ago.
            throw new ConflictException(ServerText.Localize(ServerText.CardAlreadyConnected));
        }

        audit.Record(AuditActions.PlayerConnected, nameof(User), userId.ToString(), new { playerId }, actorId);
        await unitOfWork.SaveChangesAsync(ct);
        return user.ToAdminDto(player);
    }

    public async Task DisconnectPlayerAsync(Guid actorId, Guid userId, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException(nameof(User), userId);
        EnsureNotSharedDemo(user);

        var player = await players.GetByUserIdAsync(userId, ct);
        if (player is null)
        {
            return; // 204, nothing was connected
        }

        await players.DisconnectByUserIdAsync(userId, ct);
        audit.Record(AuditActions.PlayerDisconnected, nameof(User), userId.ToString(), new { playerId = player.Id }, actorId);
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>The demo logins must keep working for every visitor, so nobody can demote or deactivate them.</summary>
    private static void EnsureNotSharedDemo(User user)
    {
        if (user.IsSharedDemo)
        {
            throw new ForbiddenException(ServerText.Localize(ServerText.DemoReadOnly));
        }
    }

    private static void EnsureIsPlayerAccount(User user)
    {
        if (user.Role != UserRole.Player)
        {
            throw new ConflictException(ServerText.Localize(ServerText.AccountMustBePlayer));
        }
    }
}
