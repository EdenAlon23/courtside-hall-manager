using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;

namespace Courtside.Services.Bookings;

/// <summary>
/// Pure booking rules (BR-02, BR-03, BR-04, BR-07, BR-09). No I/O, so every rule is unit-tested directly,
/// including daylight-saving transitions in Asia/Jerusalem.
/// </summary>
public static class BookingRules
{
    public const int MaxBookingMinutes = 8 * 60;

    /// <summary>How far ahead a booking may start. Keeps typos like 2099 out of the calendar and the reports.</summary>
    public static readonly TimeSpan MaxBookingHorizon = TimeSpan.FromDays(366);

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

        if (durationMinutes < settings.MinBookingMinutes)
        {
            errors["durationMinutes"] = [$"Minimum booking length is {settings.MinBookingMinutes} minutes."];
        }
        else if (durationMinutes > MaxBookingMinutes)
        {
            errors["durationMinutes"] = [$"Maximum booking length is {MaxBookingMinutes} minutes."];
        }
        else if (durationMinutes % settings.SlotMinutes != 0)
        {
            errors["durationMinutes"] = [$"Length must be a multiple of {settings.SlotMinutes} minutes."];
        }

        var startTime = TimeOnly.FromDateTime(startLocal);
        var minutesFromOpen = (int)(startTime - settings.OpenTime).TotalMinutes;
        var endLocal = startLocal.AddMinutes(durationMinutes);

        if (startLocal.Second != 0 || startLocal.Millisecond != 0 || startTime < settings.OpenTime || minutesFromOpen % settings.SlotMinutes != 0)
        {
            errors["startLocal"] = [$"Start time must be on the {settings.SlotMinutes}-minute grid within opening hours."];
        }
        else if (endLocal.Date != startLocal.Date || TimeOnly.FromDateTime(endLocal) > settings.CloseTime)
        {
            errors["startLocal"] = [$"The booking must end by closing time ({settings.CloseTime:HH\\:mm})."];
        }
        else if (TryToUtc(startLocal, hallTimeZone) is not { } startUtc)
        {
            errors["startLocal"] = ["This local time does not exist (daylight-saving change)."];
        }
        else if (checkPast && startUtc <= nowUtc)
        {
            errors["startLocal"] = ["Bookings cannot start in the past."];
        }
        else if (checkPast && startUtc > nowUtc.Add(MaxBookingHorizon))
        {
            errors["startLocal"] = [Validation.ServerText.Localize(Validation.ServerText.BookingTooFarAhead)];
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

    /// <summary>BR-07: cancelling less than CancellationHours before the start is "late".</summary>
    public static bool IsLateCancellation(DateTimeOffset startUtc, DateTimeOffset nowUtc, int cancellationHours) =>
        startUtc - nowUtc < TimeSpan.FromHours(cancellationHours);

    public static bool Overlaps(DateTimeOffset startA, DateTimeOffset endA, DateTimeOffset startB, DateTimeOffset endB) =>
        startA < endB && startB < endA;

    /// <summary>BR-01 per area: same court, overlapping time and overlapping area (full vs anything, or the same half).</summary>
    public static bool Clashes(BusyRangeDto busy, Guid courtId, CourtArea area, DateTimeOffset startUtc, DateTimeOffset endUtc) =>
        busy.CourtId == courtId && CourtAreas.Overlap(busy.Area, area) && Overlaps(busy.StartUtc, busy.EndUtc, startUtc, endUtc);
}
