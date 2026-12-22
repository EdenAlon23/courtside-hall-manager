using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Exceptions;

namespace Courtside.Services.Bookings;

public interface IWeekAvailabilityService
{
    Task<WeekAvailabilityDto> GetAsync(DateOnly start, Guid courtId, CancellationToken ct);
}

/// <summary>
/// Week-at-a-glance for one court (B2/D1 week view). Loads the week's bookings in a single query and rolls the
/// same per-slot rule used by <see cref="AvailabilityService"/> (<see cref="SlotAvailability"/>) up to one status
/// per hall-local clock hour, so it never disagrees with the day view.
/// </summary>
internal sealed class WeekAvailabilityService(
    IBookingRepository bookings,
    ICourtRepository courts,
    IHallSettingsRepository hallSettings,
    IClock clock) : IWeekAvailabilityService
{
    private const int MaxDaysAhead = 365;
    private const int DaysInWeek = 7;

    public async Task<WeekAvailabilityDto> GetAsync(DateOnly start, Guid courtId, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(BookingRules.ToLocal(now, clock.HallTimeZone));
        // Validate with plain int arithmetic on DayNumber before building `end`: start.AddDays(DaysInWeek - 1)
        // throws (not a 400) when start is near DateOnly.MaxValue, e.g. start=9999-12-31.
        var endDayNumber = start.DayNumber + (DaysInWeek - 1);
        if (OutOfRange(start.DayNumber, today) || endDayNumber > DateOnly.MaxValue.DayNumber || OutOfRange(endDayNumber, today))
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["start"] = ["Date is out of range."] });
        }

        var end = DateOnly.FromDayNumber(endDayNumber);

        var court = await courts.GetByIdAsync(courtId, ct);
        if (court is null || !court.IsActive)
        {
            throw new NotFoundException(nameof(Court), courtId);
        }

        var settings = await hallSettings.GetAsync(ct);
        var weekStartUtc = BookingRules.TryToUtc(start.ToDateTime(settings.OpenTime), clock.HallTimeZone) ?? now;
        var weekEndUtc = BookingRules.TryToUtc(end.ToDateTime(settings.CloseTime), clock.HallTimeZone) ?? now;
        // One query for the whole week (rule 3), not one per day.
        var busy = await bookings.GetBusyRangesAsync([courtId], weekStartUtc, weekEndUtc, null, ct);

        var days = new List<WeekDayAvailabilityDto>(DaysInWeek);
        for (var offset = 0; offset < DaysInWeek; offset++)
        {
            var day = start.AddDays(offset);
            days.Add(BuildDay(day, court, settings, busy, now));
        }

        return new WeekAvailabilityDto(start, court.Id, court.Name, court.AllowsHalfBooking, days);
    }

    private static bool OutOfRange(int dayNumber, DateOnly today) => Math.Abs(dayNumber - today.DayNumber) > MaxDaysAhead;

    private WeekDayAvailabilityDto BuildDay(DateOnly day, Court court, HallSettings settings, IReadOnlyList<BusyRangeDto> busy, DateTimeOffset now)
    {
        var open = day.ToDateTime(settings.OpenTime);
        var close = day.ToDateTime(settings.CloseTime);

        var hours = new List<(int Hour, List<SlotAvailability.Result> Slots)>();
        for (var slotStart = open; slotStart < close; slotStart = slotStart.AddMinutes(settings.SlotMinutes))
        {
            var slotEnd = slotStart.AddMinutes(settings.SlotMinutes);
            var startUtc = BookingRules.TryToUtc(slotStart, clock.HallTimeZone);
            var endUtc = BookingRules.TryToUtc(slotEnd, clock.HallTimeZone);
            var slot = startUtc is { } s && endUtc is { } e
                ? SlotAvailability.Evaluate(busy, court.Id, court.AllowsHalfBooking, s, e, now)
                : SlotAvailability.Result.Unavailable;

            var hour = slotStart.Hour;
            if (hours.Count == 0 || hours[^1].Hour != hour)
            {
                hours.Add((hour, []));
            }
            hours[^1].Slots.Add(slot);
        }

        return new WeekDayAvailabilityDto(day, [.. hours.Select(h => new WeekHourStatusDto(h.Hour, HourStatus(h.Slots)))]);
    }

    /// <summary>Rolls one hour's slots up to a single status, per the week-availability contract's status definitions.</summary>
    internal static HourAvailabilityStatus HourStatus(IReadOnlyList<SlotAvailability.Result> slots)
    {
        if (slots.All(s => s.FullFree))
        {
            return HourAvailabilityStatus.Free;
        }

        var anyBookable = slots.Any(s => s.FullFree || s.HalfAFree || s.HalfBFree);
        if (anyBookable)
        {
            return HourAvailabilityStatus.Partial;
        }

        var anyBooking = slots.Any(s => s.FullBooked || s.HalfABooked || s.HalfBBooked);
        return anyBooking ? HourAvailabilityStatus.Taken : HourAvailabilityStatus.Unavailable;
    }
}
