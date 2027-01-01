using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Bookings;
using Courtside.Services.Teams;
using Courtside.Services.Time;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Events;

public interface IEventService
{
    Task<IReadOnlyList<TeamEventDto>> ListForTeamAsync(CurrentUser user, Guid teamId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct);

    /// <summary>Player: events of every team they are on, with their own RSVP. Coach/admin: teams they coach.</summary>
    Task<IReadOnlyList<TeamEventDto>> ListMineAsync(CurrentUser user, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct);

    Task<TeamEventDto> CreateAsync(CurrentUser user, Guid teamId, UpsertTeamEventRequest request, CancellationToken ct);
    Task<TeamEventDto> UpdateAsync(CurrentUser user, Guid eventId, UpsertTeamEventRequest request, CancellationToken ct);
    Task<TeamEventDto> CancelAsync(CurrentUser user, Guid eventId, CancellationToken ct);
    Task<TeamEventDto> RsvpAsync(CurrentUser user, Guid eventId, RsvpRequest request, CancellationToken ct);
    Task<IReadOnlyList<EventRsvpRowDto>> GetRsvpsAsync(CurrentUser user, Guid eventId, CancellationToken ct);
}

internal sealed class EventService(
    ITeamEventRepository events,
    ITeamRepository teams,
    IPlayerRepository players,
    IUnitOfWork unitOfWork,
    IClock clock,
    IValidator<UpsertTeamEventRequest> validator) : IEventService
{
    private const int DefaultDays = 30;
    private const int MaxDays = 120;

    public async Task<IReadOnlyList<TeamEventDto>> ListForTeamAsync(
        CurrentUser user, Guid teamId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct)
    {
        var team = await teams.GetByIdAsync(teamId, ct) ?? throw new NotFoundException(nameof(Team), teamId);
        var me = await players.GetByUserIdAsync(user.UserId, ct);
        if (!user.CanManage(team) && me?.Memberships.Any(m => m.TeamId == teamId) != true)
        {
            throw new NotFoundException(nameof(Team), teamId);
        }
        return await ListAsync([teamId], fromUtc, toUtc, me, ct);
    }

    public async Task<IReadOnlyList<TeamEventDto>> ListMineAsync(CurrentUser user, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct)
    {
        var me = await players.GetByUserIdAsync(user.UserId, ct);
        var teamIds = new HashSet<Guid>(me?.Memberships.Select(m => m.TeamId) ?? []);
        if (user.Role != UserRole.Player)
        {
            teamIds.UnionWith((await teams.ListActiveAsync(user.UserId, demoOnly: user.IsSharedDemo, ct)).Select(t => t.Id));
        }
        return teamIds.Count == 0 ? [] : await ListAsync(teamIds, fromUtc, toUtc, me, ct);
    }

    public async Task<TeamEventDto> CreateAsync(CurrentUser user, Guid teamId, UpsertTeamEventRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var team = await teams.GetByIdAsync(teamId, ct);
        if (team is null || !user.CanManage(team))
        {
            throw new NotFoundException(nameof(Team), teamId);
        }

        var (startUtc, endUtc) = ToUtcRange(request, requireFuture: true);
        TeamEvent teamEvent = null!;
        await unitOfWork.ExecuteSeriallyAsync(async opCt => teamEvent = await AddUnderLockAsync(user, teamId, request, startUtc, endUtc, opCt), ct);
        return await ToDtoAsync(teamEvent, null, ct);
    }

    /// <summary>The check and the insert under the team's lock: a double click's second request sees the first one's event.</summary>
    private async Task<TeamEvent> AddUnderLockAsync(
        CurrentUser user, Guid teamId, UpsertTeamEventRequest request, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken ct)
    {
        await teams.LockAsync(teamId, ct);
        var team = await teams.GetByIdAsync(teamId, ct);
        if (team is null || !user.CanManage(team))
        {
            throw new NotFoundException(nameof(Team), teamId);
        }

        var title = request.Title.Trim();
        var sameTime = await events.ListAsync([teamId], startUtc, endUtc, ct);
        if (sameTime.Any(e => !e.IsCancelled && e.StartUtc == startUtc && e.EndUtc == endUtc && e.Type == request.Type && e.Title == title))
        {
            throw new ConflictException(ServerText.DuplicateEvent);
        }

        var teamEvent = new TeamEvent
        {
            Id = Guid.CreateVersion7(),
            TeamId = team.Id,
            Team = team,
            Type = request.Type,
            Title = title,
            StartUtc = startUtc,
            EndUtc = endUtc,
            Location = Clean(request.Location),
            CreatedByUserId = user.UserId,
            CreatedAt = clock.UtcNow,
        };
        events.Add(teamEvent);
        return teamEvent;
    }

    public async Task<TeamEventDto> UpdateAsync(CurrentUser user, Guid eventId, UpsertTeamEventRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var (startUtc, endUtc) = ToUtcRange(request, requireFuture: false);
        TeamEvent teamEvent = null!;
        await unitOfWork.ExecuteSeriallyAsync(async opCt => teamEvent = await UpdateUnderLockAsync(user, eventId, request, startUtc, endUtc, opCt), ct);
        return await ToDtoAsync(teamEvent, null, ct);
    }

    /// <summary>
    /// The event row stays locked until the commit, so an answer can't slip in while the time changes. A new start deletes
    /// the answers, the same rule as moving a booking: "going on Monday" says nothing about Thursday.
    /// </summary>
    private async Task<TeamEvent> UpdateUnderLockAsync(
        CurrentUser user, Guid eventId, UpsertTeamEventRequest request, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken ct)
    {
        var teamEvent = EnsureManaged(user, eventId, await events.GetByIdForUpdateAsync(eventId, ct));
        if (teamEvent.IsCancelled)
        {
            throw new ConflictException(ServerText.EventCancelled);
        }
        var now = clock.UtcNow;
        if (teamEvent.StartUtc != startUtc && (teamEvent.StartUtc > now || startUtc > now))
        {
            // Correcting the time of a past event keeps them: nobody can answer it again, and they feed the RSVP report.
            teamEvent.Rsvps.Clear();
        }
        teamEvent.Type = request.Type;
        teamEvent.Title = request.Title.Trim();
        teamEvent.StartUtc = startUtc;
        teamEvent.EndUtc = endUtc;
        teamEvent.Location = Clean(request.Location);
        return teamEvent;
    }

    public async Task<TeamEventDto> CancelAsync(CurrentUser user, Guid eventId, CancellationToken ct)
    {
        var teamEvent = await GetManagedAsync(user, eventId, ct);
        teamEvent.IsCancelled = true;
        await unitOfWork.SaveChangesAsync(ct);
        return await ToDtoAsync(teamEvent, null, ct);
    }

    public async Task<TeamEventDto> RsvpAsync(CurrentUser user, Guid eventId, RsvpRequest request, CancellationToken ct)
    {
        if (!Enum.IsDefined(request.Status))
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["status"] = ["Unknown RSVP status."] });
        }

        (TeamEvent Event, Guid PlayerId)? answered = null;
        await unitOfWork.ExecuteSeriallyAsync(async opCt => answered = await AnswerUnderLockAsync(user, eventId, request, opCt), ct);
        return await ToDtoAsync(answered!.Value.Event, answered.Value.PlayerId, ct);
    }

    /// <summary>The event row stays locked from the check to the commit, so the time can't change under the answer.</summary>
    private async Task<(TeamEvent Event, Guid PlayerId)> AnswerUnderLockAsync(CurrentUser user, Guid eventId, RsvpRequest request, CancellationToken ct)
    {
        var teamEvent = await events.GetByIdForUpdateAsync(eventId, ct) ?? throw new NotFoundException(nameof(TeamEvent), eventId);
        var me = await players.GetByUserIdAsync(user.UserId, ct);
        if (me is null || !me.Memberships.Any(m => m.TeamId == teamEvent.TeamId))
        {
            throw new NotFoundException(nameof(TeamEvent), eventId);
        }
        if (teamEvent.IsCancelled || teamEvent.StartUtc <= clock.UtcNow)
        {
            // D3: answers can change until the event starts.
            throw new ConflictException("This event has already started or was cancelled.");
        }
        if (request.StartUtc is { } seen && seen != teamEvent.StartUtc)
        {
            throw new ConflictException(ServerText.EventTimeChanged);
        }

        var now = clock.UtcNow;
        var existing = teamEvent.Rsvps.FirstOrDefault(r => r.PlayerId == me.Id);
        if (existing is null)
        {
            var rsvp = new EventRsvp { EventId = teamEvent.Id, PlayerId = me.Id, Status = request.Status, RespondedAt = now };
            events.AddRsvp(rsvp);
            // EF relationship fix-up normally adds the row to the tracked event's collection already; never count it twice.
            if (!teamEvent.Rsvps.Contains(rsvp))
            {
                teamEvent.Rsvps.Add(rsvp);
            }
        }
        else
        {
            existing.Status = request.Status;
            existing.RespondedAt = now;
        }
        return (teamEvent, me.Id);
    }

    public async Task<IReadOnlyList<EventRsvpRowDto>> GetRsvpsAsync(CurrentUser user, Guid eventId, CancellationToken ct)
    {
        var teamEvent = await GetManagedAsync(user, eventId, ct);
        var roster = await players.GetRosterAsync(teamEvent.TeamId, ct);
        var answers = teamEvent.Rsvps.ToDictionary(r => r.PlayerId);
        return [.. roster
            .Select(m => answers.TryGetValue(m.PlayerId, out var r)
                ? new EventRsvpRowDto(m.PlayerId, m.Player!.FullName, r.Status, r.RespondedAt)
                : new EventRsvpRowDto(m.PlayerId, m.Player!.FullName, null, null))
            .OrderBy(r => r.Status is null ? 0 : (int)r.Status)
            .ThenBy(r => r.FullName)];
    }

    private async Task<IReadOnlyList<TeamEventDto>> ListAsync(
        IReadOnlyCollection<Guid> teamIds, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, Player? me, CancellationToken ct)
    {
        // Npgsql only accepts UTC values, and callers may send times with any offset ("...+02:00").
        var from = (fromUtc ?? clock.UtcNow.AddHours(-12)).ToUniversalTime();
        SupportedDates.EnsureSupported("from", from);
        var to = (toUtc ?? from.AddDays(DefaultDays)).ToUniversalTime();
        SupportedDates.EnsureSupported("to", to);
        if (to <= from || (to - from).TotalDays > MaxDays)
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["to"] = [ServerText.Localize("Range must be positive and at most {0} days.", MaxDays)] });
        }

        var list = await events.ListAsync(teamIds, from, to, ct);
        var counts = await teams.CountMembersAsync(teamIds, ct);
        return [.. list.Select(e => ToDto(e, counts.GetValueOrDefault(e.TeamId), me?.Id))];
    }

    private async Task<TeamEvent> GetManagedAsync(CurrentUser user, Guid eventId, CancellationToken ct) =>
        EnsureManaged(user, eventId, await events.GetByIdAsync(eventId, ct));

    private static TeamEvent EnsureManaged(CurrentUser user, Guid eventId, TeamEvent? teamEvent)
    {
        if (teamEvent?.Team is null || !user.CanManage(teamEvent.Team))
        {
            throw new NotFoundException(nameof(TeamEvent), eventId);
        }
        return teamEvent;
    }

    private (DateTimeOffset StartUtc, DateTimeOffset EndUtc) ToUtcRange(UpsertTeamEventRequest request, bool requireFuture)
    {
        SupportedDates.EnsureSupported("startLocal", request.StartLocal.Year);
        var startUtc = BookingRules.TryToUtc(request.StartLocal, clock.HallTimeZone)
            ?? throw new RequestValidationException(new Dictionary<string, string[]> { ["startLocal"] = ["This local time does not exist."] });
        if (requireFuture && startUtc <= clock.UtcNow)
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["startLocal"] = ["Events cannot start in the past."] });
        }
        return (startUtc, startUtc.AddMinutes(request.DurationMinutes));
    }

    private async Task<TeamEventDto> ToDtoAsync(TeamEvent e, Guid? myPlayerId, CancellationToken ct)
    {
        var counts = await teams.CountMembersAsync([e.TeamId], ct);
        return ToDto(e, counts.GetValueOrDefault(e.TeamId), myPlayerId);
    }

    private TeamEventDto ToDto(TeamEvent e, int rosterCount, Guid? myPlayerId) =>
        new(
            e.Id,
            e.TeamId,
            e.Team?.Name ?? string.Empty,
            e.Team?.Color ?? "#94A3B8",
            e.BookingId,
            e.Type,
            e.Title,
            e.StartUtc,
            e.EndUtc,
            BookingRules.ToLocal(e.StartUtc, clock.HallTimeZone),
            BookingRules.ToLocal(e.EndUtc, clock.HallTimeZone),
            e.Location,
            e.IsCancelled,
            e.Rsvps.Count(r => r.Status == RsvpStatus.Going),
            e.Rsvps.Count(r => r.Status == RsvpStatus.NotGoing),
            e.Rsvps.Count(r => r.Status == RsvpStatus.Maybe),
            rosterCount,
            myPlayerId is { } id ? e.Rsvps.FirstOrDefault(r => r.PlayerId == id)?.Status : null);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

internal sealed class UpsertTeamEventRequestValidator : AbstractValidator<UpsertTeamEventRequest>
{
    public UpsertTeamEventRequestValidator()
    {
        RuleFor(r => r.Type).IsInEnum();
        RuleFor(r => r.Title).NotEmpty().MaximumLength(100);
        RuleFor(r => r.DurationMinutes).InclusiveBetween(15, 600);
        RuleFor(r => r.Location).MaximumLength(100);
    }
}
