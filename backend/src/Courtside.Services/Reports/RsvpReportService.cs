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

namespace Courtside.Services.Reports;

public interface IRsvpReportService
{
    Task<RsvpReportDto> GetAsync(CurrentUser user, Guid teamId, DateOnly fromDate, DateOnly toDate, CancellationToken ct);
}

/// <summary>
/// Extension of D3/D4: who tends to come and who tends not to answer, over a hall-local date range. Only the coach
/// of the team, or an admin, may see it (same ownership as the roster). The numbers are answers given before each
/// event, not recorded attendance - the app never learns who actually showed up.
/// </summary>
internal sealed class RsvpReportService(
    ITeamRepository teams,
    IPlayerRepository players,
    ITeamEventRepository events,
    IClock clock) : IRsvpReportService
{
    private const int MaxRangeDays = 366;

    public async Task<RsvpReportDto> GetAsync(CurrentUser user, Guid teamId, DateOnly fromDate, DateOnly toDate, CancellationToken ct)
    {
        var (from, to) = (fromDate, toDate);
        SupportedDates.EnsureSupported("from", from);
        SupportedDates.EnsureSupported("to", to);
        if (to.DayNumber < from.DayNumber || to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["to"] = [ServerText.Localize(ServerText.ReportRange, MaxRangeDays)],
            });
        }

        var team = await teams.GetByIdAsync(teamId, ct);
        if (team is null || !user.CanManage(team))
        {
            throw new NotFoundException(nameof(Team), teamId);
        }

        var tz = clock.HallTimeZone;
        var now = clock.UtcNow;

        // The report's days are hall-local; TryToUtc is null only for a wall-clock time that does not exist
        // (a spring-forward gap at midnight), which never happens for the hall's time zone in practice.
        var fromUtc = BookingRules.TryToUtc(from.ToDateTime(TimeOnly.MinValue), tz) ?? now;
        var toExclusiveUtc = BookingRules.TryToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue), tz) ?? now;

        // Rule 1: only events that have already started count, so a range reaching into today or the future is capped at now.
        var cappedToUtc = toExclusiveUtc < now ? toExclusiveUtc : now;

        var roster = await players.GetRosterAsync(teamId, ct);
        var teamEvents = cappedToUtc <= fromUtc
            ? []
            : await events.ListStartedAsync(teamId, fromUtc, cappedToUtc, ct);

        var playerRows = roster
            .Select(m => ToPlayerRow(m, teamEvents))
            .OrderByDescending(p => p.GoingRate ?? -1)
            .ThenBy(p => p.FullName, StringComparer.Ordinal)
            .ToList();

        return new RsvpReportDto(teamId, from, to, teamEvents.Count, playerRows);
    }

    private static RsvpReportPlayerDto ToPlayerRow(TeamMember member, IReadOnlyList<TeamEvent> teamEvents)
    {
        // Rule 2: a player's own eventCount holds only events that started after they joined, so a new player
        // is not marked down for events they could never have answered.
        var sinceJoined = teamEvents.Where(e => e.StartUtc > member.JoinedAt).ToList();
        var eventCount = sinceJoined.Count;

        var going = 0;
        var notGoing = 0;
        var maybe = 0;
        foreach (var e in sinceJoined)
        {
            // Rule 3: the answer that counts is the last one before the event. There is only ever one stored
            // RSVP row per (event, player) - RsvpAsync overwrites it in place - so this already is that answer.
            switch (e.Rsvps.FirstOrDefault(r => r.PlayerId == member.PlayerId)?.Status)
            {
                case RsvpStatus.Going: going++; break;
                case RsvpStatus.NotGoing: notGoing++; break;
                case RsvpStatus.Maybe: maybe++; break;
            }
        }
        var noAnswer = eventCount - going - notGoing - maybe;

        return new RsvpReportPlayerDto(
            member.PlayerId,
            member.Player!.FullName,
            member.JerseyNumber,
            member.Player.UserId is not null,
            eventCount,
            going,
            notGoing,
            maybe,
            noAnswer,
            RsvpReportMath.Rate(going, eventCount),
            RsvpReportMath.Rate(eventCount - noAnswer, eventCount));
    }
}
