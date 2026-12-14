namespace Courtside.Core.Abstractions;

/// <summary>
/// Abstracts "now" so business rules that depend on time (no bookings in the past,
/// late cancellation windows) can be unit-tested deterministically.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }

    /// <summary>The hall's local time zone (Asia/Jerusalem). All storage is UTC; this is for display and rules.</summary>
    TimeZoneInfo HallTimeZone { get; }
}
