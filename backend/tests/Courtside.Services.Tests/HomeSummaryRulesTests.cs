using Courtside.Core.Dtos;
using Courtside.Core.Enums;
using Courtside.Services.Home;

namespace Courtside.Services.Tests;

public sealed class HomeSummaryRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid MyTeam = Guid.NewGuid();
    private static readonly HashSet<Guid> PlaysIn = [MyTeam];

    private static TeamEventDto Event(double startHours, bool cancelled = false, RsvpStatus? mine = null, Guid? team = null)
    {
        var start = Now.AddHours(startHours);
        return new TeamEventDto(
            Guid.NewGuid(), team ?? MyTeam, "T", "#000000", null, TeamEventType.Practice, "P", start, start.AddHours(2),
            start.DateTime, start.AddHours(2).DateTime, null, cancelled, 0, 0, 0, 5, mine);
    }

    private static BookingDto Booking(DateTime startLocal, BookingStatus status) => new(
        Guid.NewGuid(), Guid.NewGuid(), "C", CourtArea.Full, null, null, null, Guid.NewGuid(), "B", null, Now, Now, startLocal,
        startLocal.AddHours(1), status, 1m, 0m, false, null, null, false, Now, 1);

    [Fact]
    public void NextEvent_SkipsCancelledAndEnded_ButKeepsOneThatIsRunning()
    {
        var running = Event(-1);

        Assert.Same(running, HomeSummaryRules.NextEvent([Event(5), Event(-3), Event(-1.5, cancelled: true), running], Now));
        Assert.Null(HomeSummaryRules.NextEvent([Event(-2)], Now));
        Assert.Null(HomeSummaryRules.NextEvent([], Now));
    }

    [Fact]
    public void AwaitingAnswer_CountsOnlyUnansweredUpcomingEventsOfTeamsIPlayIn()
    {
        TeamEventDto[] events =
        [
            Event(5),
            Event(100),
            Event(6, mine: RsvpStatus.Maybe),
            Event(7, cancelled: true),
            Event(-1), // started: it can no longer be answered
            Event(24 * 7), // exactly seven days ahead is outside
            Event(8, team: Guid.NewGuid()), // a team I only coach
        ];

        Assert.Equal(2, HomeSummaryRules.CountAwaitingAnswer(events, PlaysIn, Now, Now.AddDays(7)));
        Assert.Equal(0, HomeSummaryRules.CountAwaitingAnswer(events, new HashSet<Guid>(), Now, Now.AddDays(7)));
    }

    [Fact]
    public void BookingsOfTheDay_DropCancelledAndOtherDays()
    {
        var day = new DateOnly(2026, 12, 30);
        BookingDto[] all =
        [
            Booking(day.ToDateTime(new TimeOnly(8, 0)), BookingStatus.Completed),
            Booking(day.ToDateTime(new TimeOnly(9, 0)), BookingStatus.Cancelled),
            Booking(day.ToDateTime(new TimeOnly(10, 0)), BookingStatus.Pending),
            Booking(day.ToDateTime(new TimeOnly(11, 0)), BookingStatus.Confirmed),
            Booking(day.AddDays(1).ToDateTime(new TimeOnly(8, 0)), BookingStatus.Confirmed),
        ];

        Assert.Equal([all[0], all[2], all[3]], HomeSummaryRules.BookingsOf(day, all));
    }
}
