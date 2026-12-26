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
    ITeamRepository teams,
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
        (page, pageSize) = Paging.Clamp(page, pageSize, MaxPageSize);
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

        User user = null!;
        Player? connectedPlayer = null;
        await unitOfWork.ExecuteSeriallyAsync(async opCt =>
        {
            await users.LockAdminChangesAsync(opCt);
            // Locks the row before deciding anything: a connect request racing this one either finishes first (and
            // this then sees its committed role/connection) or waits here until this transaction commits.
            user = await LoadForUpdateAsync(userId, opCt);
            EnsureNotSharedDemo(user);

            if (user.Role == role)
            {
                // No-op: same role again, no sign-out, no audit entry.
                connectedPlayer = await players.GetByUserIdAsync(userId, opCt);
                return;
            }

            await EnsureHallKeepsAnAdminAsync(user, opCt);

            // Coaches and admins can both coach; a player can't. TeamService locks the same row when it assigns a coach,
            // so a team can't be handed to this account between the check and the commit.
            if (role == UserRole.Player && await teams.AnyActiveForCoachAsync(userId, opCt))
            {
                throw new ConflictException(ServerText.Localize(ServerText.UserStillCoaching));
            }

            // Rule: changing the role away from Player also disconnects the card.
            var mustDisconnect = user.Role == UserRole.Player && role != UserRole.Player;
            user.Role = role;
            user.UpdatedAt = clock.UtcNow;
            // Existing access tokens carry the old role for up to 15 minutes; force re-login so the change applies now.
            await refreshTokens.RevokeAllForUserAsync(user.Id, clock.UtcNow, opCt);
            audit.Record(AuditActions.RoleChanged, nameof(User), user.Id.ToString(), new { role = role.ToString() }, actorId);

            connectedPlayer = await players.GetByUserIdAsync(userId, opCt);
            if (mustDisconnect && connectedPlayer is not null)
            {
                await players.DisconnectByUserIdAsync(userId, opCt);
                audit.Record(AuditActions.PlayerDisconnected, nameof(User), userId.ToString(), new { playerId = connectedPlayer.Id, reason = "role-changed" }, actorId);
                connectedPlayer = null;
            }
        }, ct);

        return user.ToAdminDto(connectedPlayer);
    }

    public async Task<AdminUserDto> ChangeStatusAsync(Guid actorId, Guid userId, bool isActive, CancellationToken ct)
    {
        if (actorId == userId && !isActive)
        {
            throw new ConflictException("You cannot deactivate your own account.");
        }

        User user = null!;
        await unitOfWork.ExecuteSeriallyAsync(async opCt =>
        {
            await users.LockAdminChangesAsync(opCt);
            user = await LoadForUpdateAsync(userId, opCt);
            EnsureNotSharedDemo(user);

            if (user.IsActive == isActive)
            {
                // No-op: same status again, no sign-out, no audit entry.
                return;
            }

            if (!isActive)
            {
                await EnsureHallKeepsAnAdminAsync(user, opCt);
            }

            user.IsActive = isActive;
            user.UpdatedAt = clock.UtcNow;
            if (!isActive)
            {
                await refreshTokens.RevokeAllForUserAsync(user.Id, clock.UtcNow, opCt);
            }
            audit.Record(AuditActions.StatusChanged, nameof(User), user.Id.ToString(), new { isActive }, actorId);
        }, ct);

        var connectedPlayer = await players.GetByUserIdAsync(userId, ct);
        return user.ToAdminDto(connectedPlayer);
    }

    public async Task<IReadOnlyList<PlayerCandidateDto>> GetPlayerCandidatesAsync(Guid userId, string? search, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is not { DeletedAt: null })
        {
            throw new NotFoundException(nameof(User), userId);
        }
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

        User user = null!;
        Player? result = null;
        await unitOfWork.ExecuteSeriallyAsync(async opCt =>
        {
            // Locks the row before re-checking the role: a role change racing this one either committed first (and
            // this then sees the new, non-Player role and answers 409) or waits here until this transaction commits.
            user = await LoadForUpdateAsync(userId, opCt);
            EnsureNotSharedDemo(user);
            EnsureIsPlayerAccount(user);

            var player = await players.GetByIdAsync(playerId, opCt);
            if (player is null || player.Memberships.Count == 0)
            {
                throw new NotFoundException(nameof(Player), playerId);
            }

            if (player.UserId == userId)
            {
                // The same connection again: no-op, 200.
                result = player;
                return;
            }

            if (player.UserId is not null)
            {
                throw new ConflictException(ServerText.Localize(ServerText.CardAlreadyConnected));
            }

            var existing = await players.GetByUserIdAsync(userId, opCt);
            if (existing is not null && existing.Id != playerId)
            {
                throw new ConflictException(ServerText.Localize(ServerText.AccountAlreadyConnected));
            }

            if (!await players.TryConnectUserAsync(playerId, userId, opCt))
            {
                // Lost the race: a concurrent request connected this card (or this account) a moment ago.
                throw new ConflictException(ServerText.Localize(ServerText.CardAlreadyConnected));
            }

            audit.Record(AuditActions.PlayerConnected, nameof(User), userId.ToString(), new { playerId }, actorId);
            result = player;
        }, ct);

        return user.ToAdminDto(result);
    }

    public async Task DisconnectPlayerAsync(Guid actorId, Guid userId, CancellationToken ct) =>
        await unitOfWork.ExecuteSeriallyAsync(async opCt =>
        {
            var user = await LoadForUpdateAsync(userId, opCt);
            EnsureNotSharedDemo(user);

            var player = await players.GetByUserIdAsync(userId, opCt);
            if (player is null)
            {
                return; // 204, nothing was connected
            }

            await players.DisconnectByUserIdAsync(userId, opCt);
            audit.Record(AuditActions.PlayerDisconnected, nameof(User), userId.ToString(), new { playerId = player.Id }, actorId);
        }, ct);

    /// <summary>Locks and loads the account. A deleted one is gone for the admin too: its row only keeps old bookings linked.</summary>
    private async Task<User> LoadForUpdateAsync(Guid userId, CancellationToken ct) =>
        await users.GetByIdForUpdateAsync(userId, ct) is { DeletedAt: null } user ? user : throw new NotFoundException(nameof(User), userId);

    /// <summary>
    /// An admin can't change themselves, but two admins can demote each other at the same moment. Runs under
    /// <see cref="IUserRepository.LockAdminChangesAsync"/>, so the second request sees that the first one is done.
    /// </summary>
    private async Task EnsureHallKeepsAnAdminAsync(User user, CancellationToken ct)
    {
        if (user is { Role: UserRole.Admin, IsActive: true } && !await users.AnyOtherHallAdminAsync(user.Id, ct))
        {
            throw new ConflictException(ServerText.Localize(ServerText.LastActiveAdmin));
        }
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
