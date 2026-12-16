using Courtside.Core.Dtos;
using Courtside.Services.Holidays;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Controllers;

/// <summary>Israeli holidays (from Hebcal) for the calendar, so admins and coaches see closures before booking.</summary>
[ApiController]
[Route("api/v1/holidays")]
public sealed class HolidaysController(IHolidayService holidays) : ControllerBase
{
    /// <summary>Holidays between <paramref name="from"/> and <paramref name="to"/> (inclusive, at most 120 days).</summary>
    [HttpGet]
    [AllowAnonymous]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
    public Task<IReadOnlyList<HolidayDto>> Get([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) =>
        holidays.GetAsync(from, to, ct);
}
