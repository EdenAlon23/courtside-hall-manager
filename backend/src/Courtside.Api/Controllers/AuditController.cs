using Courtside.Api.Infrastructure.Auth;
using Courtside.Core.Dtos;
using Courtside.Services.Audit;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Controllers;

/// <summary>The audit trail of actions on personal data (hall admin only).</summary>
[ApiController]
[Route("api/v1/audit")]
[Authorize(Policy = Policies.Admin)]
// The shared demo admin would show every visitor real users' activity and IP addresses.
[DemoReadOnly]
public sealed class AuditController(IAuditService auditService) : ControllerBase
{
    /// <summary>Newest first. <paramref name="action"/> matches by prefix ("player" finds player.added, player.deleted, ...).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AuditEntryDto>>(StatusCodes.Status200OK)]
    public async Task<PagedResult<AuditEntryDto>> Search(
        [FromQuery] string? action, [FromQuery] Guid? userId, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        Response.Headers.CacheControl = "no-store";
        return await auditService.SearchAsync(action, userId, from, to, page, pageSize, ct);
    }
}
