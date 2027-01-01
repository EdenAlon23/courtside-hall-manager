using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Bookings;
using Courtside.Services.Time;
using Courtside.Services.Validation;

namespace Courtside.Services.Reports;

public interface IUtilizationReportService
{
    Task<UtilizationReportDto> GetAsync(DateOnly fromDate, DateOnly toDate, Guid? courtId, CancellationToken ct);
}

/// <summary>
/// B8: how full the hall is by court, weekday and hour, so the admin can find the dead hours.
/// Only Confirmed/Completed bookings count (BR rules in the contract); half-court bookings count as half.
/// </summary>
internal sealed class UtilizationReportService(
    IBookingRepository bookings,
    ICourtRepository courts,
    IHallSettingsRepository hallSettingsRepository,
    IClock clock) : IUtilizationReportService
{
    private const int MaxRangeDays = 92;

    public async Task<UtilizationReportDto> GetAsync(DateOnly fromDate, DateOnly toDate, Guid? courtId, CancellationToken ct)
    {
        var (from, to) = (fromDate, toDate);
        SupportedDates.EnsureSupported("from", from);
        SupportedDates.EnsureSupported("to", to);
        if (to.DayNumber < from.DayNumber || to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["to"] = [ServerText.Localize(ServerText.ReportRange, MaxRangeDays)],
            });
        }

        var activeCourts = await courts.ListAsync(includeInactive: false, ct);
        if (courtId is { } id && activeCourts.All(c => c.Id != id))
        {
            throw new NotFoundException(nameof(Court), id);
        }

        var settings = await hallSettingsRepository.GetAsync(ct);
        var tz = clock.HallTimeZone;
        var now = clock.UtcNow;

        // The report's days are hall-local; TryToUtc is null only for a wall-clock time that does not exist
        // (a spring-forward gap at midnight), which never happens for the hall's time zone in practice.
        var fromUtc = BookingRules.TryToUtc(from.ToDateTime(TimeOnly.MinValue), tz) ?? now;
        var toExclusiveUtc = BookingRules.TryToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue), tz) ?? now;

        var scopeCourtIds = activeCourts.Select(c => c.Id).ToHashSet();
        var segments = scopeCourtIds.Count == 0
            ? []
            : await bookings.ListForUtilizationAsync(scopeCourtIds, fromUtc, toExclusiveUtc, ct);

        var dailyOpenHours = UtilizationMath.TotalOpenHours(settings.OpenTime, settings.CloseTime);
        var openHoursOfDay = UtilizationMath.OpenHoursOfDay(settings.OpenTime, settings.CloseTime);
        var numDays = to.DayNumber - from.DayNumber + 1;

        var occurrences = new Dictionary<DayOfWeek, int>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            occurrences[day.DayOfWeek] = occurrences.GetValueOrDefault(day.DayOfWeek) + 1;
        }

        var bookedByCourt = new Dictionary<Guid, double>();
        var bookedByCell = new Dictionary<(DayOfWeek Day, int Hour), double>();

        foreach (var segment in segments)
        {
            var areaShare = (double)segment.Area.PriceShare();
            var startLocal = BookingRules.ToLocal(segment.StartUtc, tz);
            var endLocal = BookingRules.ToLocal(segment.EndUtc, tz);

            for (var date = startLocal.Date; date <= endLocal.Date; date = date.AddDays(1))
            {
                var dateOnly = DateOnly.FromDateTime(date);
                if (dateOnly < from || dateOnly > to)
                {
                    continue;
                }

                var startOfDayHours = date == startLocal.Date ? startLocal.TimeOfDay.TotalHours : 0;
                var endOfDayHours = date == endLocal.Date ? endLocal.TimeOfDay.TotalHours : 24;

                foreach (var (hour, hoursOpen) in UtilizationMath.SplitByHour(startOfDayHours, endOfDayHours, settings.OpenTime, settings.CloseTime))
                {
                    var bookedHours = hoursOpen * areaShare;
                    bookedByCourt[segment.CourtId] = bookedByCourt.GetValueOrDefault(segment.CourtId) + bookedHours;
                    if (courtId is null || segment.CourtId == courtId)
                    {
                        var key = (dateOnly.DayOfWeek, hour);
                        bookedByCell[key] = bookedByCell.GetValueOrDefault(key) + bookedHours;
                    }
                }
            }
        }

        var courtRows = activeCourts
            .Select(court =>
            {
                var booked = UtilizationMath.RoundHours(bookedByCourt.GetValueOrDefault(court.Id));
                var available = UtilizationMath.RoundHours(numDays * dailyOpenHours);
                return new UtilizationCourtDto(court.Id, court.Name, booked, available, UtilizationMath.Utilization(booked, available));
            })
            .ToList();

        var scopeCourtCount = courtId is null ? activeCourts.Count : 1;
        var totalBookedHours = courtId is null ? bookedByCourt.Values.Sum() : bookedByCourt.GetValueOrDefault(courtId.Value);
        var totalBooked = UtilizationMath.RoundHours(totalBookedHours);
        var totalAvailable = UtilizationMath.RoundHours(numDays * dailyOpenHours * scopeCourtCount);
        var total = new UtilizationSummaryDto(totalBooked, totalAvailable, UtilizationMath.Utilization(totalBooked, totalAvailable));

        var cells = new List<UtilizationCellDto>();
        foreach (var dayOfWeek in WeekOrder)
        {
            if (!occurrences.TryGetValue(dayOfWeek, out var dayCount))
            {
                continue;
            }

            foreach (var (hour, hourShare) in openHoursOfDay)
            {
                var booked = UtilizationMath.RoundHours(bookedByCell.GetValueOrDefault((dayOfWeek, hour)));
                var available = UtilizationMath.RoundHours(dayCount * hourShare * scopeCourtCount);
                cells.Add(new UtilizationCellDto(dayOfWeek, hour, booked, available, UtilizationMath.Utilization(booked, available)));
            }
        }

        return new UtilizationReportDto(from, to, total, courtRows, cells);
    }

    // Sunday to Saturday, matching System.DayOfWeek's own numbering (Sunday = 0 ... Saturday = 6).
    private static readonly DayOfWeek[] WeekOrder =
    [
        DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
        DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday,
    ];
}
