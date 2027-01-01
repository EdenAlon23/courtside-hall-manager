using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Exceptions;
using Courtside.Services.Teams;
using Courtside.Services.Validation;

namespace Courtside.Services.Bookings;

internal static class BookingMappings
{
    public static BookingDto ToDto(this Booking b, CurrentUser user, DateTimeOffset nowUtc, TimeZoneInfo hallTimeZone)
    {
        var isHidden = IsBookerHiddenFrom(b, user);
        return new(
            b.Id,
            b.CourtId,
            b.Court?.Name ?? string.Empty,
            b.Area,
            b.TeamId,
            b.Team?.Name,
            b.Team?.Color,
            isHidden ? Guid.Empty : b.BookedByUserId,
            BookerNameFor(b, user),
            b.SeriesId,
            b.StartUtc,
            b.EndUtc,
            BookingRules.ToLocal(b.StartUtc, hallTimeZone),
            BookingRules.ToLocal(b.EndUtc, hallTimeZone),
            b.Status,
            b.Price,
            b.Payments.Sum(p => p.Amount),
            b.IsLateCancellation,
            isHidden ? null : b.CancellationReason,
            isHidden ? null : b.Notes,
            b.IsActive && b.StartUtc > nowUtc && CanManage(b, user) && !isHidden,
            b.CreatedAt,
            b.Version);
    }

    public static BookingDetailsDto ToDetailsDto(this Booking b, CurrentUser user, DateTimeOffset nowUtc, TimeZoneInfo hallTimeZone)
    {
        // The reference is free text, and often the payer's name.
        var isHidden = IsBookerHiddenFrom(b, user);
        return new(
            b.ToDto(user, nowUtc, hallTimeZone),
            [.. b.Payments.OrderBy(p => p.PaidAt).Select(p => isHidden ? p.ToDto() with { Reference = null } : p.ToDto())]);
    }

    public static PaymentDto ToDto(this Payment p) => new(p.Id, p.BookingId, p.Amount, p.Method, p.PaidAt, p.Reference);

    /// <summary>
    /// The demo passwords are public, so a demo login sees a real person's booking without anything personal. A booker
    /// that was not loaded counts as a real person. A real team's booking is that team's, whoever made it, and a team loaded
    /// without its coach counts as real. Every reply that names a booker has to go through here.
    /// </summary>
    private static bool IsBookerHiddenFrom(Booking b, CurrentUser user) =>
        user.IsSharedDemo
        && (b.BookedBy is not { IsSharedDemo: true } || (b.TeamId is not null && (b.Team is null || !TeamAccess.IsDemoTeam(b.Team))));

    public static string BookerNameFor(Booking b, CurrentUser user) =>
        IsBookerHiddenFrom(b, user) ? ServerText.Localize(ServerText.Guest) : b.BookedBy?.FullName ?? string.Empty;

    /// <summary>For every change to a booking, after checking that the caller may see it.</summary>
    public static void EnsureMayChange(Booking b, CurrentUser user)
    {
        if (IsBookerHiddenFrom(b, user))
        {
            throw new ForbiddenException(ServerText.Localize(ServerText.DemoOthersBooking));
        }
    }

    /// <summary>
    /// BR-05: the admin always. A team's booking belongs to the team's current coach, not to whoever made it (they may have
    /// left the team since); a booking without a team belongs to the person who made it. The list query has the same rule.
    /// </summary>
    public static bool CanManage(Booking b, CurrentUser user) =>
        user.IsAdmin || (b.TeamId is null ? b.BookedByUserId == user.UserId : b.Team is not null && user.CanManage(b.Team));
}
