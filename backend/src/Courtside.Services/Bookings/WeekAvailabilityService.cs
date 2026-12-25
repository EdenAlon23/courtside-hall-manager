using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Exceptions;
using Courtside.Services.Validation;

namespace Courtside.Services.Bookings;

public interface IWeekAvailabilityService
{
    Task<WeekAvailabilityDto> GetAsync(DateOnly start, Guid? courtId, CancellationToken ct);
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

    public async Task<WeekAvailabilityDto> GetAsync(DateOnly start, Guid? courtId, CancellationToken ct)
    {
        if (courtId is not { } resolvedCourtId)
        {
            // Missing is a 400, not a 404 (Guid model binding silently defaults to Guid.Empty instead of flagging
            // the query string as invalid when the key is absent, so the service must catch it itself).
            throw new RequestValidationException(new Dictionary<string, string[]> { ["courtId"] = ["courtId is required."] });
        }

        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(BookingRules.ToLocal(now, clock.HallTimeZone));
        // Validate with plain int arithmetic on DayNumber before building `end`: start.AddDays(DaysInWeek - 1)
        // throws (not a 400) when start is near DateOnly.MaxValue, e.g. start=9999-12-31.
        var endDayNumber = start.DayNumber + (DaysInWeek - 1);
        if (OutOfRange(start.DayNumber, today) || endDayNumber > DateOnly.MaxValue.DayNumber || OutOfRange(endDayNumber, today))
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["start"] = [ServerText.Localize(ServerText.DateOutOfRange)] });
        }

        var end = DateOnly.FromDayNumber(endDayNumber);

        var court = await courts.GetByIdAsync(resolvedCourtId, ct);
        if (court is null || !court.IsActive)
        {
            throw new NotFoundException(nameof(Court), resolvedCourtId);
        }

        var settings = await hallSettings.GetAsync(ct);
        var weekStartUtc = BookingRules.TryToUtc(start.ToDateTime(settings.OpenTime), clock.HallTimeZone) ?? now;
        var weekEndUtc = BookingRules.TryToUtc(end.ToDateTime(settings.CloseTime), clock.HallTimeZone) ?? now;
        // One query for the whole week (rule 3), not one per day.
        var busy = await bookings.GetBusyRangesAsync([resolvedCourtId], weekStartUtc, weekEndUtc, null, ct);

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

        var slots = new List<(DateTime Start, DateTime End, SlotAvailability.Result Result)>();
        for (var slotStart = open; slotStart < close; slotStart = slotStart.AddMinutes(settings.SlotMinutes))
        {
            var slotEnd = slotStart.AddMinutes(settings.SlotMinutes);
            var startUtc = BookingRules.TryToUtc(slotStart, clock.HallTimeZone);
            var endUtc = BookingRules.TryToUtc(slotEnd, clock.HallTimeZone);
            var result = startUtc is { } s && endUtc is { } e
                ? SlotAvailability.Evaluate(busy, court.Id, court.AllowsHalfBooking, s, e, now)
                : SlotAvailability.Result.Unavailable;
            slots.Add((slotStart, slotEnd, result));
        }

        // One bucket per clock hour the hall is open in, starting at the hour that holds `open` (e.g. hour 7 for a
        // 07:30 opening). A slot counts in every clock hour it overlaps (rule: a slot that straddles two clock
        // hours, e.g. 08:30-09:30 with 60-minute slots, belongs in both hour 8 and hour 9), not only the hour it
        // starts in.
        var hours = new List<WeekHourStatusDto>();
        for (var hourStart = day.ToDateTime(new TimeOnly(open.Hour, 0)); hourStart < close; hourStart = hourStart.AddHours(1))
        {
            var hourEnd = hourStart.AddHours(1);
            var hourSlots = slots.Where(s => s.Start < hourEnd && s.End > hourStart).Select(s => s.Result).ToList();
            hours.Add(new WeekHourStatusDto(hourStart.Hour, HourStatus(hourSlots)));
        }

        return new WeekDayAvailabilityDto(day, hours);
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
