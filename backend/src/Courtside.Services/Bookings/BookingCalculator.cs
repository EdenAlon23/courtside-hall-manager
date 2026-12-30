using Courtside.Core.Abstractions;
using Courtside.Core.Entities;
using Courtside.Core.Enums;

namespace Courtside.Services.Bookings;

internal sealed class BookingCalculator(IClock clock) : IBookingCalculator
{
    public DateTimeOffset? TryGetStartUtc(DateTime startLocal, int durationMinutes, HallSettings settings) =>
        BookingRules.ValidateWindow(startLocal, durationMinutes, settings, clock.UtcNow, clock.HallTimeZone, checkPast: false).Count == 0
            ? BookingRules.TryToUtc(startLocal, clock.HallTimeZone)
            : null;

    public decimal CalculatePrice(Court court, HallSettings settings, DateTime startLocal, int durationMinutes, CourtArea area) =>
        BookingRules.CalculatePrice(court, settings, startLocal, durationMinutes, area);
}
