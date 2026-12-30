using Courtside.Core.Entities;
using Courtside.Core.Enums;

namespace Courtside.Core.Abstractions;

/// <summary>
/// The hall's booking rules for code that may not reference the Services layer (the demo schedule in Data).
/// Implemented there on top of the same pure functions a real booking goes through, so no rule exists twice.
/// </summary>
public interface IBookingCalculator
{
    /// <summary>The UTC start, or null when the slot breaks the opening hours, the grid, the minimum length or a clock change.</summary>
    DateTimeOffset? TryGetStartUtc(DateTime startLocal, int durationMinutes, HallSettings settings);

    decimal CalculatePrice(Court court, HallSettings settings, DateTime startLocal, int durationMinutes, CourtArea area);
}
