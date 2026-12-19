using Courtside.Api.Infrastructure.Auth;
using Courtside.Core.Dtos;
using Courtside.Services.Users;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Controllers;

/// <summary>User administration (Admin only).</summary>
[ApiController]
[Route("api/v1/users")]
[Authorize(Policy = Policies.Admin)]
// The demo admin is shared by every visitor: it can neither change accounts nor list real users' e-mails and phones.
[DemoReadOnly]
public sealed class UsersController(IUserService userService) : ControllerBase
{
    /// <summary>Lists users, optionally filtered by name or e-mail.</summary>
    [HttpGet]
    public Task<PagedResult<UserDto>> Search([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        userService.SearchAsync(search, page, pageSize, ct);

    /// <summary>Changes a user's role. The user's sessions are revoked so the new role applies immediately.</summary>
    [HttpPatch("{id:guid}/role")]
    public Task<UserDto> ChangeRole(Guid id, ChangeRoleRequest request, CancellationToken ct) =>
        userService.ChangeRoleAsync(User.GetUserId(), id, request.Role, ct);

    /// <summary>Activates or deactivates a user.</summary>
    [HttpPatch("{id:guid}/status")]
    public Task<UserDto> ChangeStatus(Guid id, ChangeStatusRequest request, CancellationToken ct) =>
        userService.ChangeStatusAsync(User.GetUserId(), id, request.IsActive, ct);
}
