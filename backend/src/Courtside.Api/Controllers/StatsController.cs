using Courtside.Api.Infrastructure.Auth;
using Courtside.Core.Dtos;
using Courtside.Services.Nba;
using Courtside.Services.Stats;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Controllers;

/// <summary>Game box scores, the players table with NBA "twins", and live NBA data. Ownership rules live in StatsService.</summary>
[ApiController]
[Route("api/v1")]
[Authorize]
public sealed class StatsController(IStatsService stats, INbaDataService nba) : ControllerBase
{
    [HttpGet("teams/{teamId:guid}/games")]
    public Task<IReadOnlyList<TeamGameDto>> ListGames(Guid teamId, CancellationToken ct) =>
        stats.ListGamesAsync(User.ToCurrentUser(), teamId, ct);

    /// <summary>Records a game and each player's box score. Coach of the team or admin.</summary>
    [HttpPost("teams/{teamId:guid}/games")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    [ProducesResponseType<TeamGameDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TeamGameDto>> RecordGame(Guid teamId, RecordGameRequest request, CancellationToken ct)
    {
        var game = await stats.RecordGameAsync(User.ToCurrentUser(), teamId, request, ct);
        return Created($"/api/v1/teams/{teamId}/games", game);
    }

    [HttpDelete("teams/{teamId:guid}/games/{gameId:guid}")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteGame(Guid teamId, Guid gameId, CancellationToken ct)
    {
        await stats.DeleteGameAsync(User.ToCurrentUser(), teamId, gameId, ct);
        return NoContent();
    }

    /// <summary>Players and teams the caller can see, with season averages and their closest NBA players and teams.</summary>
    [HttpGet("stats/twins")]
    public Task<TwinsResponse> Twins(CancellationToken ct) => stats.GetTwinsAsync(User.ToCurrentUser(), ct);

    /// <summary>Today's NBA games with live scores (cached 30 seconds).</summary>
    [HttpGet("nba/scoreboard")]
    public async Task<NbaScoreboardDto> Scoreboard(CancellationToken ct)
    {
        Response.Headers.CacheControl = "private, max-age=30";
        return await nba.GetScoreboardAsync(ct);
    }

    /// <summary>
    /// NBA headshots and logos, served from our origin so the site's CSP and COEP stay same-origin only.
    /// Anonymous because &lt;img&gt; tags send no bearer token; the inputs are strictly validated ids, and responses are cached.
    /// </summary>
    [HttpGet("nba/images/players/{playerId}")]
    [AllowAnonymous]
    public Task<IActionResult> PlayerImage(string playerId, CancellationToken ct) => ImageAsync(NbaImageKind.Player, playerId, ct);

    [HttpGet("nba/images/teams/{abbreviation}")]
    [AllowAnonymous]
    public Task<IActionResult> TeamImage(string abbreviation, CancellationToken ct) => ImageAsync(NbaImageKind.Team, abbreviation, ct);

    private async Task<IActionResult> ImageAsync(NbaImageKind kind, string key, CancellationToken ct)
    {
        var image = await nba.GetImageAsync(kind, key, ct);
        if (image is null)
        {
            return NotFound();
        }
        Response.Headers.CacheControl = "public, max-age=86400";
        return File(image.Content, image.ContentType);
    }
}
