using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;

namespace Courtside.Services.Users;

public interface IUserService
{
    Task<PagedResult<UserDto>> SearchAsync(string? search, int page, int pageSize, CancellationToken ct);
    Task<UserDto> ChangeRoleAsync(Guid actorId, Guid userId, UserRole role, CancellationToken ct);
    Task<UserDto> ChangeStatusAsync(Guid actorId, Guid userId, bool isActive, CancellationToken ct);
}

internal sealed class UserService(IUserRepository users, IRefreshTokenRepository refreshTokens, IUnitOfWork unitOfWork, IAuditTrail audit, IClock clock) : IUserService
{
    public const int MaxPageSize = 100;

    public async Task<PagedResult<UserDto>> SearchAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var (items, total) = await users.SearchAsync(search?.Trim(), page, pageSize, ct);
        return new PagedResult<UserDto>([.. items.Select(u => u.ToDto())], page, pageSize, total);
    }

    public async Task<UserDto> ChangeRoleAsync(Guid actorId, Guid userId, UserRole role, CancellationToken ct)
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
        user.Role = role;
        user.UpdatedAt = clock.UtcNow;
        // Existing access tokens carry the old role for up to 15 minutes; force re-login so the change applies now.
        await refreshTokens.RevokeAllForUserAsync(user.Id, clock.UtcNow, ct);
        audit.Record(AuditActions.RoleChanged, nameof(User), user.Id.ToString(), new { role = role.ToString() }, actorId);
        await unitOfWork.SaveChangesAsync(ct);
        return user.ToDto();
    }

    public async Task<UserDto> ChangeStatusAsync(Guid actorId, Guid userId, bool isActive, CancellationToken ct)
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
        return user.ToDto();
    }

    /// <summary>The demo logins must keep working for every visitor, so nobody can demote or deactivate them.</summary>
    private static void EnsureNotSharedDemo(User user)
    {
        if (user.IsSharedDemo)
        {
            throw new ForbiddenException(Validation.ServerText.Localize(Validation.ServerText.DemoReadOnly));
        }
    }
}
