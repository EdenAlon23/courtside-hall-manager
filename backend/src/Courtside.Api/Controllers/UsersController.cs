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
    public Task<PagedResult<AdminUserDto>> Search([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        userService.SearchAsync(search, page, pageSize, ct);

    /// <summary>Changes a user's role. The user's sessions are revoked so the new role applies immediately; moving away
    /// from Player also disconnects the connected player card, if any.</summary>
    [HttpPatch("{id:guid}/role")]
    public Task<AdminUserDto> ChangeRole(Guid id, ChangeRoleRequest request, CancellationToken ct) =>
        userService.ChangeRoleAsync(User.GetUserId(), id, request.Role, ct);

    /// <summary>Activates or deactivates a user.</summary>
    [HttpPatch("{id:guid}/status")]
    public Task<AdminUserDto> ChangeStatus(Guid id, ChangeStatusRequest request, CancellationToken ct) =>
        userService.ChangeStatusAsync(User.GetUserId(), id, request.IsActive, ct);

    /// <summary>Cards this (Player) account could be connected to: not connected to anyone, on at least one team.</summary>
    [HttpGet("{id:guid}/player-candidates")]
    [ProducesResponseType<IReadOnlyList<PlayerCandidateDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<IReadOnlyList<PlayerCandidateDto>> GetPlayerCandidates(Guid id, [FromQuery] string? search, CancellationToken ct) =>
        userService.GetPlayerCandidatesAsync(id, search, ct);

    /// <summary>Connects the account to a player's card (A4). Idempotent for the same connection; 409 for any other.</summary>
    [HttpPut("{id:guid}/player")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AdminUserDto> ConnectPlayer(Guid id, ConnectPlayerRequest request, CancellationToken ct) =>
        userService.ConnectPlayerAsync(User.GetUserId(), id, request, ct);

    /// <summary>Disconnects the account's card. 204 even when nothing was connected.</summary>
    [HttpDelete("{id:guid}/player")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DisconnectPlayer(Guid id, CancellationToken ct)
    {
        await userService.DisconnectPlayerAsync(User.GetUserId(), id, ct);
        return NoContent();
    }
}
