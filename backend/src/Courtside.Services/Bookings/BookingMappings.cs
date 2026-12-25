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
            b.CreatedAt);

    public static PaymentDto ToDto(this Payment p) => new(p.Id, p.BookingId, p.Amount, p.Method, p.PaidAt, p.Reference);

    /// <summary>BR-05: admin, the person who booked, or the coach of the booking's team.</summary>
    public static bool CanManage(Booking b, CurrentUser user) =>
        user.IsAdmin || b.BookedByUserId == user.UserId || (b.Team is not null && user.CanManage(b.Team));
}
