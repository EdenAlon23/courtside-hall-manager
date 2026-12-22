using Courtside.Api.Infrastructure.Auth;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Exceptions;
using Courtside.Services.Events;
using Courtside.Services.Reports;
using Courtside.Services.Teams;
using Courtside.Services.Validation;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Controllers;

/// <summary>Teams, rosters and team events. Ownership (coach of the team, or admin) is enforced in the services.</summary>
[ApiController]
[Route("api/v1/teams")]
[Authorize]
public sealed class TeamsController(
    ITeamService teamService,
    ITeamImageService imageService,
    IRosterService rosterService,
    IRosterImportService rosterImportService,
    IEventService eventService,
    IRsvpReportService rsvpReportService) : ControllerBase
{
    /// <summary>Active teams the caller can book for (booking form).</summary>
    [HttpGet]
    public Task<IReadOnlyList<TeamSummaryDto>> List(CancellationToken ct) => teamService.ListForAsync(User.ToCurrentUser(), ct);

    /// <summary>Teams page: admin all, coach own, player the teams they play in.</summary>
    [HttpGet("details")]
    public Task<IReadOnlyList<TeamDetailsDto>> ListDetails([FromQuery] bool includeInactive = false, CancellationToken ct = default) =>
        teamService.ListDetailsAsync(User.ToCurrentUser(), includeInactive, ct);

    [HttpGet("{id:guid}")]
    public Task<TeamDetailsDto> Get(Guid id, CancellationToken ct) => teamService.GetAsync(User.ToCurrentUser(), id, ct);

    [HttpPost]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    [ProducesResponseType<TeamDetailsDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TeamDetailsDto>> Create(UpsertTeamRequest request, CancellationToken ct)
    {
        var team = await teamService.CreateAsync(User.ToCurrentUser(), request, ct);
        return CreatedAtAction(nameof(Get), new { id = team.Id }, team);
    }

    /// <summary>Edit, or deactivate with isActive=false (teams with history are never hard-deleted).</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    public Task<TeamDetailsDto> Update(Guid id, UpsertTeamRequest request, CancellationToken ct) =>
        teamService.UpdateAsync(User.ToCurrentUser(), id, request, ct);

    /// <summary>Users who can coach a team (for the admin's "coach" picker).</summary>
    /// <summary>The team image. Private cache: the URL carries ?v={imageUpdatedAt}, so a new upload gets a new URL.</summary>
    [HttpGet("{id:guid}/image")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetImage(Guid id, CancellationToken ct)
    {
        var image = await imageService.GetAsync(User.ToCurrentUser(), id, ct);
        Response.Headers.CacheControl = "private, max-age=604800";
        return File(image.Content, image.ContentType);
    }

    /// <summary>Uploads or replaces the team image (multipart field "file"; PNG, JPEG or WebP, up to 1 MB).</summary>
    [HttpPut("{id:guid}/image")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    [RequestSizeLimit(TeamImage.MaxBytes + 64 * 1024)]
    [ProducesResponseType<TeamImageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<TeamImageResponse> SetImage(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file.Length > TeamImage.MaxBytes)
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["file"] = ["The image must be 1 MB or smaller."] });
        }
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return new TeamImageResponse(await imageService.SetAsync(User.ToCurrentUser(), id, buffer.ToArray(), ct));
    }

    [HttpDelete("{id:guid}/image")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteImage(Guid id, CancellationToken ct)
    {
        await imageService.DeleteAsync(User.ToCurrentUser(), id, ct);
        return NoContent();
    }

    [HttpGet("coaches")]
    [Authorize(Policy = Policies.Admin)]
    public Task<IReadOnlyList<CoachOptionDto>> Coaches(CancellationToken ct) => teamService.ListCoachesAsync(ct);

    [HttpGet("{id:guid}/players")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    public Task<IReadOnlyList<RosterEntryDto>> Roster(Guid id, CancellationToken ct) => rosterService.GetRosterAsync(User.ToCurrentUser(), id, ct);

    /// <summary>Adds a new player (name + phone) or links an existing one (playerId) to the team.</summary>
    [HttpPost("{id:guid}/players")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    [ProducesResponseType<RosterEntryDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<RosterEntryDto>> AddPlayer(Guid id, AddPlayerToTeamRequest request, CancellationToken ct)
    {
        var entry = await rosterService.AddPlayerAsync(User.ToCurrentUser(), id, request, ct);
        return CreatedAtAction(nameof(Roster), new { id }, entry);
    }

    /// <summary>
    /// Imports up to 100 players from a CSV (C3). dryRun=true checks everything and saves nothing; the coach's
    /// privacy-notice confirmation is required only to actually save. All-or-nothing: see <see cref="RosterImportResultDto"/>.
    /// Reading the upload and enforcing the 64 KB limit happens here: the Services layer takes raw bytes, not
    /// ASP.NET Core's <see cref="IFormFile"/>.
    /// </summary>
    [HttpPost("{id:guid}/players/import")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    [RequestSizeLimit(RosterImportParser.MaxFileBytes + 16 * 1024)]
    [ProducesResponseType<RosterImportResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<RosterImportResultDto> ImportPlayers(
        Guid id, IFormFile? file, [FromForm] bool privacyNoticeGiven, [FromQuery] bool dryRun, CancellationToken ct)
    {
        var fileBytes = await ReadRosterFileAsync(file, ct);
        return await rosterImportService.ImportAsync(User.ToCurrentUser(), id, fileBytes, privacyNoticeGiven, dryRun, ct);
    }

    private static async Task<byte[]> ReadRosterFileAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["file"] = [ServerText.Localize(ServerText.RosterImportFileRequired)] });
        }
        if (file.Length > RosterImportParser.MaxFileBytes)
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["file"] = [ServerText.Localize(ServerText.RosterImportFileTooLarge)] });
        }
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }

    [HttpPut("{id:guid}/players/{playerId:guid}")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    public Task<RosterEntryDto> UpdatePlayer(Guid id, Guid playerId, UpdatePlayerRequest request, CancellationToken ct) =>
        rosterService.UpdatePlayerAsync(User.ToCurrentUser(), id, playerId, request, ct);

    [HttpPatch("{id:guid}/players/{playerId:guid}/membership")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    public Task<RosterEntryDto> UpdateMembership(Guid id, Guid playerId, UpdateMembershipRequest request, CancellationToken ct) =>
        rosterService.UpdateMembershipAsync(User.ToCurrentUser(), id, playerId, request, ct);

    /// <summary>Removes the player from this team only (the player record stays).</summary>
    [HttpDelete("{id:guid}/players/{playerId:guid}")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemovePlayer(Guid id, Guid playerId, CancellationToken ct)
    {
        await rosterService.RemovePlayerAsync(User.ToCurrentUser(), id, playerId, ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/events")]
    public Task<IReadOnlyList<TeamEventDto>> Events(Guid id, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, CancellationToken ct) =>
        eventService.ListForTeamAsync(User.ToCurrentUser(), id, from, to, ct);

    [HttpPost("{id:guid}/events")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    [ProducesResponseType<TeamEventDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TeamEventDto>> CreateEvent(Guid id, UpsertTeamEventRequest request, CancellationToken ct)
    {
        var created = await eventService.CreateAsync(User.ToCurrentUser(), id, request, ct);
        return CreatedAtAction(nameof(Events), new { id }, created);
    }

    /// <summary>
    /// Extension of D3/D4: how the team's players tend to answer RSVPs over a hall-local date range (at most 366 days).
    /// Only the coach of the team, or an admin; answers given in advance, not recorded attendance.
    /// </summary>
    [HttpGet("{id:guid}/rsvp-report")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    [ProducesResponseType<RsvpReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<RsvpReportDto> RsvpReport(Guid id, [FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) =>
        rsvpReportService.GetAsync(User.ToCurrentUser(), id, from, to, ct);
}

[ApiController]
[Route("api/v1/events")]
[Authorize]
public sealed class EventsController(IEventService eventService) : ControllerBase
{
    /// <summary>My upcoming events (player: teams I play in, with my RSVP).</summary>
    [HttpGet("mine")]
    public Task<IReadOnlyList<TeamEventDto>> Mine([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, CancellationToken ct) =>
        eventService.ListMineAsync(User.ToCurrentUser(), from, to, ct);

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    public Task<TeamEventDto> Update(Guid id, UpsertTeamEventRequest request, CancellationToken ct) =>
        eventService.UpdateAsync(User.ToCurrentUser(), id, request, ct);

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    public Task<TeamEventDto> Cancel(Guid id, CancellationToken ct) => eventService.CancelAsync(User.ToCurrentUser(), id, ct);

    /// <summary>Going / NotGoing / Maybe. Only rostered players with an app account, until the event starts.</summary>
    [HttpPut("{id:guid}/rsvp")]
    public Task<TeamEventDto> Rsvp(Guid id, RsvpRequest request, CancellationToken ct) =>
        eventService.RsvpAsync(User.ToCurrentUser(), id, request.Status, ct);

    /// <summary>Every roster player with their answer (null = no answer yet).</summary>
    [HttpGet("{id:guid}/rsvps")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    public Task<IReadOnlyList<EventRsvpRowDto>> Rsvps(Guid id, CancellationToken ct) => eventService.GetRsvpsAsync(User.ToCurrentUser(), id, ct);
}

public sealed record TeamImageResponse(DateTimeOffset ImageUpdatedAt);
