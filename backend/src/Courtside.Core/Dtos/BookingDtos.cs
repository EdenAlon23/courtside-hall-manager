using Courtside.Core.Enums;

namespace Courtside.Core.Dtos;

/// <summary>
/// Clients send hall-local wall-clock times ("2026-12-08T20:00", no offset) because that is what a person picks in a form;
/// the server owns the conversion to UTC (BR-09). Responses carry both, so clients never do time-zone math.
/// </summary>
/// <param name="CreateTeamEvent">D2: also add a practice to the team's calendar (players can RSVP to it).</param>
public sealed record CreateBookingRequest(Guid CourtId, Guid? TeamId, DateTime StartLocal, int DurationMinutes, string? Notes, bool CreateTeamEvent = false, CourtArea Area = CourtArea.Full);

public sealed record UpdateBookingRequest(Guid CourtId, DateTime StartLocal, int DurationMinutes, string? Notes, CourtArea Area = CourtArea.Full);

public sealed record CancelBookingRequest(string? Reason);

public sealed record CreateSeriesRequest(
    Guid CourtId,
    Guid? TeamId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    int DurationMinutes,
    DateOnly FromDate,
    DateOnly ToDate,
    string? Notes,
    CourtArea Area = CourtArea.Full);

/// <param name="Version">Changes whenever the booking changes. Sent back when approving, so an admin approves what they saw.</param>
public sealed record BookingDto(
    Guid Id,
    Guid CourtId,
    string CourtName,
    CourtArea Area,
    Guid? TeamId,
    string? TeamName,
    string? TeamColor,
    Guid BookedByUserId,
    string BookedByName,
    Guid? SeriesId,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    DateTime StartLocal,
    DateTime EndLocal,
    BookingStatus Status,
    decimal Price,
    decimal PaidAmount,
    bool IsLateCancellation,
    string? CancellationReason,
    string? Notes,
    bool CanEdit,
    DateTimeOffset CreatedAt,
    uint Version);

public sealed record BookingDetailsDto(BookingDto Booking, IReadOnlyList<PaymentDto> Payments);

/// <summary>A slot that is taken, without any personal details (safe for the public availability endpoint).</summary>
public sealed record BusyRangeDto(Guid CourtId, DateTimeOffset StartUtc, DateTimeOffset EndUtc, CourtArea Area = CourtArea.Full);

/// <summary>A concrete alternative offered when the requested slot is taken.</summary>
public sealed record BookingAlternativeDto(Guid CourtId, string CourtName, DateTime StartLocal, DateTime EndLocal, CourtArea Area = CourtArea.Full);

public enum SeriesOccurrenceState
{
    Available = 1,
    Conflict = 2,
    Past = 3,
}

public sealed record SeriesOccurrenceDto(DateOnly Date, DateTime StartLocal, DateTime EndLocal, SeriesOccurrenceState State);

public sealed record SeriesResultDto(
    Guid? SeriesId,
    bool DryRun,
    decimal PricePerOccurrence,
    IReadOnlyList<SeriesOccurrenceDto> Occurrences,
    IReadOnlyList<BookingDto> Created);

/// <param name="IsAvailable">The whole court is free.</param>
/// <param name="HalfAAvailable">Half A is free (always false on a court that cannot be split).</param>
/// <summary>
/// One slot of one court. The *Available flags say whether it can be booked now (free and still in the future);
/// HalfABooked/HalfBBooked say only whether a booking covers that half, for the live hall map, which also shows the past.
/// </summary>
public sealed record AvailabilitySlotDto(
    DateTime StartLocal,
    DateTime EndLocal,
    bool IsAvailable,
    bool HalfAAvailable,
    bool HalfBAvailable,
    bool HalfABooked = false,
    bool HalfBBooked = false);

public sealed record CourtAvailabilityDto(Guid CourtId, string CourtName, bool AllowsHalfBooking, IReadOnlyList<AvailabilitySlotDto> Slots);

public sealed record AvailabilityDto(DateOnly Date, int SlotMinutes, int MinBookingMinutes, IReadOnlyList<CourtAvailabilityDto> Courts);

public sealed record RecordPaymentRequest(decimal Amount, PaymentMethod Method, string? Reference);

public sealed record PaymentDto(Guid Id, Guid BookingId, decimal Amount, PaymentMethod Method, DateTimeOffset PaidAt, string? Reference);

public sealed record OutstandingPaymentRowDto(
    Guid BookingId,
    string CourtName,
    string? TeamName,
    string BookedByName,
    DateTime StartLocal,
    BookingStatus Status,
    bool IsLateCancellation,
    decimal Price,
    decimal Paid,
    decimal Outstanding);

public sealed record OutstandingPaymentsReportDto(IReadOnlyList<OutstandingPaymentRowDto> Rows, decimal TotalOutstanding);

/// <summary>Booked vs. available hours, with the ratio (0-1) rounded to 4 digits; hours are rounded to 2 digits.</summary>
public sealed record UtilizationSummaryDto(double BookedHours, double AvailableHours, double Utilization);

public sealed record UtilizationCourtDto(Guid CourtId, string CourtName, double BookedHours, double AvailableHours, double Utilization);

/// <summary><paramref name="Hour"/> 18 means 18:00-19:00, hall-local. Covers every weekday in the range and every open hour.</summary>
public sealed record UtilizationCellDto(DayOfWeek DayOfWeek, int Hour, double BookedHours, double AvailableHours, double Utilization);

/// <summary>
/// How full the hall was in [From, To] (both days included, hall-local). <see cref="Courts"/> always lists every active
/// court; <see cref="Total"/> and <see cref="Cells"/> cover either one court or all active courts together.
/// </summary>
public sealed record UtilizationReportDto(
    DateOnly From,
    DateOnly To,
    UtilizationSummaryDto Total,
    IReadOnlyList<UtilizationCourtDto> Courts,
    IReadOnlyList<UtilizationCellDto> Cells);

public sealed record TeamSummaryDto(Guid Id, string Name, string? AgeGroup, string Color, Guid CoachUserId, string CoachName, DateTimeOffset? ImageUpdatedAt = null);
