namespace Courtside.Services.Reports;

/// <summary>
/// Pure calculations behind the utilization report (B8). No I/O, so opening-hour edges (a hall that opens or
/// closes on a half hour) and the hour split of a booking are unit-tested directly.
/// </summary>
public static class UtilizationMath
{
    /// <summary>One open hour-of-day and the share of it (0-1] that falls inside opening hours.</summary>
    public readonly record struct HourShare(int Hour, double Hours);

    /// <summary>Total open hours in one day, e.g. 07:30-23:00 is 15.5.</summary>
    public static double TotalOpenHours(TimeOnly open, TimeOnly close) =>
        Math.Max(0, (close.ToTimeSpan() - open.ToTimeSpan()).TotalHours);

    /// <summary>
    /// Every hour-of-day (0-23) during which the hall is open at all, with how much of that hour is open.
    /// BR-04: if the hall opens at 07:30, hour 7 has 0.5.
    /// </summary>
    public static IReadOnlyList<HourShare> OpenHoursOfDay(TimeOnly open, TimeOnly close)
    {
        var openHours = open.ToTimeSpan().TotalHours;
        var closeHours = close.ToTimeSpan().TotalHours;
        var result = new List<HourShare>();
        for (var hour = 0; hour < 24; hour++)
        {
            var share = Math.Min(hour + 1, closeHours) - Math.Max(hour, openHours);
            if (share > 0)
            {
                result.Add(new HourShare(hour, share));
            }
        }
        return result;
    }

    /// <summary>
    /// Splits one booking segment that falls on a single hall-local calendar day into the open hours it covers.
    /// <paramref name="startOfDayHours"/>/<paramref name="endOfDayHours"/> are hours since local midnight (0-24),
    /// already clipped to that one day. Time outside opening hours is dropped (BR-05).
    /// </summary>
    public static IEnumerable<HourShare> SplitByHour(double startOfDayHours, double endOfDayHours, TimeOnly open, TimeOnly close)
    {
        var openHours = open.ToTimeSpan().TotalHours;
        var closeHours = close.ToTimeSpan().TotalHours;
        var clipStart = Math.Max(startOfDayHours, openHours);
        var clipEnd = Math.Min(endOfDayHours, closeHours);
        if (clipEnd <= clipStart)
        {
            yield break;
        }

        for (var hour = (int)Math.Floor(clipStart); hour < clipEnd; hour++)
        {
            var segmentStart = Math.Max(clipStart, hour);
            var segmentEnd = Math.Min(clipEnd, hour + 1);
            if (segmentEnd > segmentStart)
            {
                yield return new HourShare(hour, segmentEnd - segmentStart);
            }
        }
    }

    /// <summary>Hours shown to the client: rounded to 2 digits.</summary>
    public static double RoundHours(double hours) => Math.Round(hours, 2, MidpointRounding.AwayFromZero);

    /// <summary>0 when nothing is available, else bookedHours/availableHours rounded to 4 digits.</summary>
    public static double Utilization(double bookedHours, double availableHours) =>
        availableHours <= 0 ? 0 : Math.Round(bookedHours / availableHours, 4, MidpointRounding.AwayFromZero);
}
