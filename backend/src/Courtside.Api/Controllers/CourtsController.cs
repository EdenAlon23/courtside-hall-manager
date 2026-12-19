using Courtside.Api.Infrastructure.Auth;
using Courtside.Core.Dtos;
using Courtside.Services.Courts;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Controllers;

[ApiController]
[Route("api/v1/courts")]
public sealed class CourtsController(ICourtService courtService) : ControllerBase
{
    /// <summary>Public list of active courts. Admins can pass includeInactive=true.</summary>
    [HttpGet]
    [AllowAnonymous]
    public Task<IReadOnlyList<CourtDto>> List([FromQuery] bool includeInactive = false, CancellationToken ct = default) =>
        courtService.ListAsync(includeInactive && User.IsInRole(nameof(Core.Enums.UserRole.Admin)), ct);

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public Task<CourtDto> Get(Guid id, CancellationToken ct) => courtService.GetAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Policies.Admin)]
    [DemoReadOnly]
    [ProducesResponseType<CourtDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CourtDto>> Create(UpsertCourtRequest request, CancellationToken ct)
    {
        var court = await courtService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = court.Id }, court);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.Admin)]
    [DemoReadOnly]
    public Task<CourtDto> Update(Guid id, UpsertCourtRequest request, CancellationToken ct) =>
        courtService.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Admin)]
    [DemoReadOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await courtService.DeleteAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/hall-settings")]
public sealed class HallSettingsController(IHallSettingsService settingsService) : ControllerBase
{
    /// <summary>Opening hours and booking rules (public: the calendar needs them before login).</summary>
    [HttpGet]
    [AllowAnonymous]
    public Task<HallSettingsDto> Get(CancellationToken ct) => settingsService.GetAsync(ct);

    [HttpPut]
    [Authorize(Policy = Policies.Admin)]
    [DemoReadOnly]
    public Task<HallSettingsDto> Update(UpdateHallSettingsRequest request, CancellationToken ct) =>
        settingsService.UpdateAsync(request, ct);
}
