using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Validation;

namespace Courtside.Services.Bookings;

public interface IAvailabilityService
{
    Task<AvailabilityDto> GetAsync(DateOnly day, Guid? courtId, CancellationToken ct);
}

/// <summary>
/// Public slot grid for one day. It exposes only "free/taken" per slot, never who booked, so it is safe without login
/// and is what players and visitors see in the hall calendar.
/// </summary>
internal sealed class AvailabilityService(
    IBookingRepository bookings,
    ICourtRepository courts,
    IHallSettingsRepository hallSettings,
    IClock clock) : IAvailabilityService
{
    private const int MaxDaysAhead = 365;

    public async Task<AvailabilityDto> GetAsync(DateOnly day, Guid? courtId, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(BookingRules.ToLocal(now, clock.HallTimeZone));
        if (day.DayNumber - today.DayNumber > MaxDaysAhead || today.DayNumber - day.DayNumber > MaxDaysAhead)
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["day"] = [ServerText.Localize(ServerText.DateOutOfRange)] });
        }

        var settings = await hallSettings.GetAsync(ct);
        var activeCourts = (await courts.ListAsync(includeInactive: false, ct))
            .Where(c => courtId is null || c.Id == courtId)
            .ToList();

        var open = day.ToDateTime(settings.OpenTime);
        var close = day.ToDateTime(settings.CloseTime);
        var dayStartUtc = BookingRules.TryToUtc(open, clock.HallTimeZone) ?? now;
        var dayEndUtc = BookingRules.TryToUtc(close, clock.HallTimeZone) ?? now;
        var busy = activeCourts.Count == 0
            ? []
            : await bookings.GetBusyRangesAsync([.. activeCourts.Select(c => c.Id)], dayStartUtc, dayEndUtc, null, ct);

        var result = new List<CourtAvailabilityDto>(activeCourts.Count);
        foreach (var court in activeCourts)
        {
            var slots = new List<AvailabilitySlotDto>();
            for (var slotStart = open; slotStart < close; slotStart = slotStart.AddMinutes(settings.SlotMinutes))
            {
                var slotEnd = slotStart.AddMinutes(settings.SlotMinutes);
                var startUtc = BookingRules.TryToUtc(slotStart, clock.HallTimeZone);
                var endUtc = BookingRules.TryToUtc(slotEnd, clock.HallTimeZone);
                var slot = startUtc is { } s && endUtc is { } e
                    ? SlotAvailability.Evaluate(busy, court.Id, court.AllowsHalfBooking, s, e, now)
                    : SlotAvailability.Result.Unavailable;
                slots.Add(new AvailabilitySlotDto(
                    slotStart,
                    slotEnd,
                    slot.FullFree,
                    slot.HalfAFree,
                    slot.HalfBFree,
                    slot.HalfABooked,
                    slot.HalfBBooked));
            }
            result.Add(new CourtAvailabilityDto(court.Id, court.Name, court.AllowsHalfBooking, slots));
        }

        return new AvailabilityDto(day, settings.SlotMinutes, settings.MinBookingMinutes, result);
    }
}
