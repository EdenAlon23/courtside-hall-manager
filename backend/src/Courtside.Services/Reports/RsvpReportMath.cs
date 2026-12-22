namespace Courtside.Services.Reports;

/// <summary>
/// Pure calculations behind the RSVP report: the rates shown per player. No I/O, so the zero-events edge case
/// (null rates) and the rounding are unit-tested directly.
/// </summary>
public static class RsvpReportMath
{
    /// <summary><paramref name="numerator"/> / <paramref name="eventCount"/>, rounded to 4 digits, or null when there were no events.</summary>
    public static double? Rate(int numerator, int eventCount) =>
        eventCount <= 0 ? null : Math.Round(numerator / (double)eventCount, 4, MidpointRounding.AwayFromZero);
}
