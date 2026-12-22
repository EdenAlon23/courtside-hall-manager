namespace Courtside.Core.Dtos;

/// <summary>
/// One clock hour of one day, rolled up from the same slot-level rules as <see cref="AvailabilitySlotDto"/>
/// (see the week-availability API contract).
/// </summary>
public enum HourAvailabilityStatus
{
    /// <summary>Every slot in the hour can be booked for the whole court.</summary>
    Free = 1,

    /// <summary>No slot in the hour can be booked, not even one half, and at least one booking is in it.</summary>
    Taken = 2,

    /// <summary>Something in the hour can be booked, but not everything.</summary>
    Partial = 3,

    /// <summary>Nothing can be booked and there is no booking in it (it is in the past).</summary>
    Unavailable = 4,
}

/// <summary><paramref name="Hour"/> is the hall-local clock hour (18 means 18:00-19:00, or less if opening/closing falls inside it).</summary>
public sealed record WeekHourStatusDto(int Hour, HourAvailabilityStatus Status);

public sealed record WeekDayAvailabilityDto(DateOnly Date, IReadOnlyList<WeekHourStatusDto> Hours);

/// <summary>Week view of one court (B2/D1): no booking details, only free/taken/partial/unavailable per hour.</summary>
public sealed record WeekAvailabilityDto(
    DateOnly Start,
    Guid CourtId,
    string CourtName,
    bool AllowsHalfBooking,
    IReadOnlyList<WeekDayAvailabilityDto> Days);
