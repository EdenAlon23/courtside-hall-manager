using System.Reflection;

using Courtside.Core.Abstractions;

using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Controllers;

/// <summary>Public information about the running API (used by the frontend status banner).</summary>
[ApiController]
[Route("api/v1/meta")]
public sealed class MetaController(IClock clock, IHostEnvironment environment) : ControllerBase
{
    /// <summary>Returns the API name, version, environment and the current hall-local time.</summary>
    [HttpGet]
    [ProducesResponseType<MetaResponse>(StatusCodes.Status200OK)]
    public ActionResult<MetaResponse> Get()
    {
        var utcNow = clock.UtcNow;
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
        return Ok(new MetaResponse(
            Name: "Courtside API",
            Version: version,
            Environment: environment.EnvironmentName,
            ServerTimeUtc: utcNow,
            HallLocalTime: TimeZoneInfo.ConvertTime(utcNow, clock.HallTimeZone)));
    }
}

public sealed record MetaResponse(
    string Name,
    string Version,
    string Environment,
    DateTimeOffset ServerTimeUtc,
    DateTimeOffset HallLocalTime);
