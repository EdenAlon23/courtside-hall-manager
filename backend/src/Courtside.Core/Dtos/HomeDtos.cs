namespace Courtside.Core.Dtos;

/// <summary>What a signed-in user sees first. <see cref="Coach"/> and <see cref="Admin"/> are null for every other role.</summary>
/// <param name="Date">Today in the hall time zone.</param>
/// <param name="EventsAwaitingMyAnswer">Events of the teams the caller plays in, in the next 7 days, without their answer.</param>
public sealed record HomeSummaryDto(
    DateOnly Date,
    int UnreadMessages,
    TeamEventDto? NextEvent,
    int EventsAwaitingMyAnswer,
    IReadOnlyList<BookingDto> TodayBookings,
    CoachHomeDto? Coach,
    AdminHomeDto? Admin);

/// <param name="MissingAnswers">Roster places without an answer, over the teams' events in the next 7 days.</param>
public sealed record CoachHomeDto(int TeamCount, int UpcomingBookings, int MissingAnswers);

/// <summary>Utilizations are ratios (0-1), as in the utilization report.</summary>
public sealed record AdminHomeDto(
    int PendingApprovals,
    decimal OutstandingTotal,
    int OutstandingCount,
    double TodayUtilization,
    double WeekUtilization);
