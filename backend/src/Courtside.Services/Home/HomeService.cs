using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Enums;
using Courtside.Services.Bookings;
using Courtside.Services.Events;
using Courtside.Services.Messaging;
using Courtside.Services.Reports;

namespace Courtside.Services.Home;

public interface IHomeService
{
    Task<HomeSummaryDto> GetAsync(CurrentUser user, CancellationToken ct);
}

/// <summary>
/// The personal home page. It only combines the existing services, so each number follows the same rule (and the same
/// visibility) as the screen it links to. The calls run one after another because they share one DbContext.
/// </summary>
internal sealed class HomeService(
    IEventService eventService,
    IBookingService bookingService,
    IMessagingService messagingService,
    IPaymentService paymentService,
    IUtilizationReportService utilizationReportService,
    IPlayerRepository players,
    ITeamRepository teams,
    ITeamEventRepository teamEvents,
    IClock clock) : IHomeService
{
    private const int UpcomingDays = 7;
    private const int NextEventDays = 30;

    public async Task<HomeSummaryDto> GetAsync(CurrentUser user, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var weekEnd = now.AddDays(UpcomingDays);
        var today = DateOnly.FromDateTime(BookingRules.ToLocal(now, clock.HallTimeZone));

        var myEvents = await eventService.ListMineAsync(user, now, now.AddDays(NextEventDays), ct);
        var playerCard = await players.GetByUserIdAsync(user.UserId, ct);
        var playsIn = playerCard?.Memberships.Select(m => m.TeamId).ToHashSet() ?? [];

        return new HomeSummaryDto(
            today,
            await messagingService.CountUnreadAsync(user, ct),
            HomeSummaryRules.NextEvent(myEvents, now),
            HomeSummaryRules.CountAwaitingAnswer(myEvents, playsIn, now, weekEnd),
            await GetTodayBookingsAsync(user, today, ct),
            user.Role == UserRole.Coach ? await GetCoachAsync(user, now, weekEnd, ct) : null,
            user.IsAdmin ? await GetAdminAsync(user, today, ct) : null);
    }

    private async Task<IReadOnlyList<BookingDto>> GetTodayBookingsAsync(CurrentUser user, DateOnly today, CancellationToken ct)
    {
        var from = StartOfDayUtc(today);
        var to = StartOfDayUtc(today.AddDays(1));
        return HomeSummaryRules.BookingsOf(today, await bookingService.ListAsync(user, from, to, null, null, ct));
    }

    private async Task<CoachHomeDto> GetCoachAsync(CurrentUser user, DateTimeOffset now, DateTimeOffset weekEnd, CancellationToken ct) =>
        new(
            await teams.CountActiveForCoachAsync(user.UserId, ct),
            await bookingService.CountUpcomingAsync(user, weekEnd, ct),
            await teamEvents.CountMissingAnswersAsync(user.UserId, now, weekEnd, ct));

    private async Task<AdminHomeDto> GetAdminAsync(CurrentUser user, DateOnly today, CancellationToken ct)
    {
        var outstanding = await paymentService.GetOutstandingAsync(user, ct);
        var day = await utilizationReportService.GetAsync(today, today, null, ct);
        var week = await utilizationReportService.GetAsync(today, today.AddDays(UpcomingDays - 1), null, ct);
        return new AdminHomeDto(
            await bookingService.CountPendingApprovalsAsync(user, ct),
            outstanding.TotalOutstanding,
            outstanding.Rows.Count,
            day.Total.Utilization,
            week.Total.Utilization);
    }

    // Midnight always exists in the hall's time zone (its clocks change at 02:00), so the fallback is never used in practice.
    private DateTimeOffset StartOfDayUtc(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        return BookingRules.TryToUtc(midnight, clock.HallTimeZone) ?? new DateTimeOffset(midnight, TimeSpan.Zero);
    }
}
