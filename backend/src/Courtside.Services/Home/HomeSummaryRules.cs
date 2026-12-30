using Courtside.Core.Dtos;
using Courtside.Core.Enums;

namespace Courtside.Services.Home;

/// <summary>Pure selections behind the home page, over lists the existing services already returned for this user.</summary>
public static class HomeSummaryRules
{
    /// <summary>The first event that is not cancelled and has not ended (one that is running now still counts).</summary>
    public static TeamEventDto? NextEvent(IEnumerable<TeamEventDto> myEvents, DateTimeOffset nowUtc) =>
        myEvents.Where(e => !e.IsCancelled && e.EndUtc > nowUtc).MinBy(e => e.StartUtc);

    /// <summary>
    /// Events that wait for the caller's own answer. Only teams they play in: a coach also sees the events of the teams
    /// they coach, but is not asked to answer those.
    /// </summary>
    public static int CountAwaitingAnswer(
        IEnumerable<TeamEventDto> myEvents, IReadOnlySet<Guid> playsInTeamIds, DateTimeOffset nowUtc, DateTimeOffset untilUtc) =>
        myEvents.Count(e => !e.IsCancelled && e.MyRsvp is null && e.StartUtc > nowUtc && e.StartUtc < untilUtc && playsInTeamIds.Contains(e.TeamId));

    /// <summary>The day's bookings without the cancelled ones, in the order they came (start time, then court order).</summary>
    public static IReadOnlyList<BookingDto> BookingsOf(DateOnly day, IEnumerable<BookingDto> bookings) =>
        [.. bookings.Where(b => b.Status != BookingStatus.Cancelled && DateOnly.FromDateTime(b.StartLocal) == day)];
}
