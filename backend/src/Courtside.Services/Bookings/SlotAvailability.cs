using Courtside.Core.Dtos;
using Courtside.Core.Enums;

namespace Courtside.Services.Bookings;

/// <summary>
/// BR-01 at slot level: whether each area of a court can be booked, and whether a booking already occupies it.
/// Pure and I/O-free so the day grid (<see cref="AvailabilityService"/>) and the week summary
/// (<see cref="WeekAvailabilityService"/>) compute the exact same thing from the same busy ranges, per the
/// week-availability contract's "reuse that logic instead of copying it".
/// </summary>
public static class SlotAvailability
{
    /// <summary><c>*Free</c> is free and still in the future; <c>*Booked</c> only says a booking covers that area (regardless of time).</summary>
    public readonly record struct Result(bool FullFree, bool HalfAFree, bool HalfBFree, bool FullBooked, bool HalfABooked, bool HalfBBooked)
    {
        /// <summary>Neither bookable nor booked, e.g. a daylight-saving gap that has no real local time.</summary>
        public static readonly Result Unavailable = new(false, false, false, false, false, false);
    }

    public static Result Evaluate(
        IReadOnlyCollection<BusyRangeDto> busy,
        Guid courtId,
        bool allowsHalfBooking,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        DateTimeOffset nowUtc)
    {
        bool Booked(CourtArea area) => busy.Any(b => BookingRules.Clashes(b, courtId, area, startUtc, endUtc));
        bool Free(CourtArea area) => startUtc > nowUtc && !Booked(area);

        // A court that cannot be split never has a half-court booking against it (BR enforced at creation), so the
        // *Booked flags need no extra gating; only *Free is gated, exactly like the pre-existing day grid.
        return new Result(
            Free(CourtArea.Full),
            allowsHalfBooking && Free(CourtArea.HalfA),
            allowsHalfBooking && Free(CourtArea.HalfB),
            Booked(CourtArea.Full),
            Booked(CourtArea.HalfA),
            Booked(CourtArea.HalfB));
    }
}
