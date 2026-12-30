using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Services.Teams;

namespace Courtside.Services.Bookings;

internal static class BookingMappings
{
    public static BookingDto ToDto(this Booking b, CurrentUser user, DateTimeOffset nowUtc, TimeZoneInfo hallTimeZone) =>
        new(
            b.Id,
            b.CourtId,
            b.Court?.Name ?? string.Empty,
            b.Area,
            b.TeamId,
            b.Team?.Name,
            b.Team?.Color,
            b.BookedByUserId,
            b.BookedBy?.FullName ?? string.Empty,
            b.SeriesId,
            b.StartUtc,
            b.EndUtc,
            BookingRules.ToLocal(b.StartUtc, hallTimeZone),
            BookingRules.ToLocal(b.EndUtc, hallTimeZone),
            b.Status,
            b.Price,
            b.Payments.Sum(p => p.Amount),
            b.IsLateCancellation,
            b.CancellationReason,
            b.Notes,
            b.IsActive && b.StartUtc > nowUtc && CanManage(b, user),
            b.CreatedAt,
            b.Version);

    public static PaymentDto ToDto(this Payment p) => new(p.Id, p.BookingId, p.Amount, p.Method, p.PaidAt, p.Reference);

    /// <summary>
    /// BR-05: the admin always. A team's booking belongs to the team's current coach, not to whoever made it (they may have
    /// left the team since); a booking without a team belongs to the person who made it. The list query has the same rule.
    /// </summary>
    public static bool CanManage(Booking b, CurrentUser user) =>
        user.IsAdmin || (b.TeamId is null ? b.BookedByUserId == user.UserId : b.Team is not null && user.CanManage(b.Team));
}
