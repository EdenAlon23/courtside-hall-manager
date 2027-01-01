using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Services.Time;
using Courtside.Services.Validation;

namespace Courtside.Services.Bookings;

/// <summary>
/// Pure booking rules (BR-02, BR-03, BR-04, BR-07, BR-09). No I/O, so every rule is unit-tested directly,
/// including daylight-saving transitions in Asia/Jerusalem.
/// </summary>
public static class BookingRules
{
    public const int MaxBookingMinutes = 8 * 60;

    /// <summary>The number is also in <see cref="ServerText.TooManyUpcomingBookings"/>.</summary>
    public const int MaxUpcomingPerPlayer = 5;

    /// <summary>How far ahead a booking may start. Keeps typos like 2099 out of the calendar and the reports.</summary>
    public static readonly TimeSpan MaxBookingHorizon = TimeSpan.FromDays(366);

    public static bool IsBeyondHorizon(DateTimeOffset startUtc, DateTimeOffset nowUtc) => startUtc > nowUtc.Add(MaxBookingHorizon);

    /// <summary>Converts a hall-local wall-clock time to UTC. Returns null for a time that does not exist (spring-forward gap).</summary>
    public static DateTimeOffset? TryToUtc(DateTime local, TimeZoneInfo hallTimeZone)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (hallTimeZone.IsInvalidTime(unspecified))
        {
            return null;
        }
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(unspecified, hallTimeZone), TimeSpan.Zero);
    }

    public static DateTime ToLocal(DateTimeOffset utc, TimeZoneInfo hallTimeZone) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(utc, hallTimeZone).DateTime, DateTimeKind.Unspecified);

    /// <summary>
    /// Checks opening hours, slot grid, minimum/maximum length and "not in the past".
    /// Returns field errors keyed like the request properties (empty when valid).
    /// </summary>
    public static Dictionary<string, string[]> ValidateWindow(
        DateTime startLocal,
        int durationMinutes,
        HallSettings settings,
        DateTimeOffset nowUtc,
        TimeZoneInfo hallTimeZone,
        bool checkPast = true)
    {
        var errors = new Dictionary<string, string[]>();
        if (!SupportedDates.IsSupported(startLocal.Year))
        {
            // Checked first: the arithmetic below overflows at the ends of the .NET calendar.
            errors["startLocal"] = [ServerText.Localize(ServerText.DateOutOfRange)];
            return errors;
        }

        if (durationMinutes < settings.MinBookingMinutes)
        {
            errors["durationMinutes"] = [ServerText.Localize("Minimum booking length is {0} minutes.", settings.MinBookingMinutes)];
        }
        else if (durationMinutes > MaxBookingMinutes)
        {
            errors["durationMinutes"] = [ServerText.Localize("Maximum booking length is {0} minutes.", MaxBookingMinutes)];
        }
        else if (durationMinutes % settings.SlotMinutes != 0)
        {
            errors["durationMinutes"] = [ServerText.Localize("Length must be a multiple of {0} minutes.", settings.SlotMinutes)];
        }

        var startTime = TimeOnly.FromDateTime(startLocal);
        var minutesFromOpen = (int)(startTime - settings.OpenTime).TotalMinutes;
        var endLocal = startLocal.AddMinutes(durationMinutes);

        if (startLocal.Second != 0 || startLocal.Millisecond != 0 || startTime < settings.OpenTime || minutesFromOpen % settings.SlotMinutes != 0)
        {
            errors["startLocal"] = [ServerText.Localize("Start time must be on the {0}-minute grid within opening hours.", settings.SlotMinutes)];
        }
        else if (endLocal.Date != startLocal.Date || TimeOnly.FromDateTime(endLocal) > settings.CloseTime)
        {
            errors["startLocal"] = [ServerText.Localize("The booking must end by closing time ({0:HH\\:mm}).", settings.CloseTime)];
        }
        else if (TryToUtc(startLocal, hallTimeZone) is not { } startUtc)
        {
            errors["startLocal"] = [ServerText.Localize("This local time does not exist (daylight-saving change).")];
        }
        else if (checkPast && startUtc <= nowUtc)
        {
            errors["startLocal"] = [ServerText.Localize("Bookings cannot start in the past.")];
        }
        else if (checkPast && IsBeyondHorizon(startUtc, nowUtc))
        {
            errors["startLocal"] = [ServerText.Localize(ServerText.BookingTooFarAhead)];
        }

        return errors;
    }

    /// <summary>
    /// BR-04: hourly rate × length, where each minute inside the peak window uses the peak rate (when the court has one).
    /// Rounded to agorot with AwayFromZero, the convention for prices shown to customers.
    /// </summary>
    /// <summary>BR-04 for a court area: a half court costs half the full-court price.</summary>
    public static decimal CalculatePrice(Court court, HallSettings settings, DateTime startLocal, int durationMinutes, CourtArea area) =>
        Math.Round(CalculatePrice(court, settings, startLocal, durationMinutes) * area.PriceShare(), 2, MidpointRounding.AwayFromZero);

    public static decimal CalculatePrice(Court court, HallSettings settings, DateTime startLocal, int durationMinutes)
    {
        var peakMinutes = 0;
        if (court.PeakHourlyRate.HasValue && settings.PeakStart is { } peakStart && settings.PeakEnd is { } peakEnd)
        {
            for (var minute = 0; minute < durationMinutes; minute++)
            {
                var time = TimeOnly.FromDateTime(startLocal.AddMinutes(minute));
                if (time >= peakStart && time < peakEnd)
                {
                    peakMinutes++;
                }
            }
        }

        var regularMinutes = durationMinutes - peakMinutes;
        var total = ((regularMinutes * court.HourlyRate) + (peakMinutes * (court.PeakHourlyRate ?? court.HourlyRate))) / 60m;
        return Math.Round(total, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Does the request change the court, area, start or length (and not just the notes)?</summary>
    public static bool IsMove(Booking booking, UpdateBookingRequest request, TimeZoneInfo hallTimeZone) =>
        booking.CourtId != request.CourtId
        || booking.Area != request.Area
        || ToLocal(booking.StartUtc, hallTimeZone) != request.StartLocal
        || booking.EndUtc - booking.StartUtc != TimeSpan.FromMinutes(request.DurationMinutes);

    /// <summary>
    /// The practice's times after its booking moved. Exactly the booking's old times: the new ones. Edited by the coach:
    /// shifted as much as the booking's start, or the booking's times when that no longer fits inside the booking.
    /// A booking that only changed court keeps the practice as it is.
    /// </summary>
    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) MovePractice(
        (DateTimeOffset StartUtc, DateTimeOffset EndUtc) practice,
        (DateTimeOffset StartUtc, DateTimeOffset EndUtc) oldBooking,
        (DateTimeOffset StartUtc, DateTimeOffset EndUtc) newBooking)
    {
        if (oldBooking == newBooking)
        {
            return practice;
        }
        var shift = newBooking.StartUtc - oldBooking.StartUtc;
        var shifted = (StartUtc: practice.StartUtc + shift, EndUtc: practice.EndUtc + shift);
        return practice != oldBooking && shifted.StartUtc >= newBooking.StartUtc && shifted.EndUtc <= newBooking.EndUtc ? shifted : newBooking;
    }

    /// <summary>
    /// Registration is open to everyone, so one player can't fill the hall. Coaches and admins have no limit.
    /// </summary>
    public static bool IsAtUpcomingLimit(UserRole role, int upcomingBookings) =>
        role == UserRole.Player && upcomingBookings >= MaxUpcomingPerPlayer;

    /// <summary>BR-07 for a booking: a pending request was never confirmed, so withdrawing it is never "late".</summary>
    public static bool IsLateCancellation(Booking booking, DateTimeOffset nowUtc, int cancellationHours) =>
        booking.Status == BookingStatus.Confirmed && IsLateCancellation(booking.StartUtc, nowUtc, cancellationHours);

    /// <summary>BR-07: cancelling less than CancellationHours before the start is "late".</summary>
    public static bool IsLateCancellation(DateTimeOffset startUtc, DateTimeOffset nowUtc, int cancellationHours) =>
        startUtc - nowUtc < TimeSpan.FromHours(cancellationHours);

    public static bool Overlaps(DateTimeOffset startA, DateTimeOffset endA, DateTimeOffset startB, DateTimeOffset endB) =>
        startA < endB && startB < endA;

    /// <summary>BR-01 per area: same court, overlapping time and overlapping area (full vs anything, or the same half).</summary>
    public static bool Clashes(BusyRangeDto busy, Guid courtId, CourtArea area, DateTimeOffset startUtc, DateTimeOffset endUtc) =>
        busy.CourtId == courtId && CourtAreas.Overlap(busy.Area, area) && Overlaps(busy.StartUtc, busy.EndUtc, startUtc, endUtc);
}
