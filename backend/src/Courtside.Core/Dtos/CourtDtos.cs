namespace Courtside.Core.Dtos;

public sealed record CourtDto(
    Guid Id,
    string Name,
    string? Description,
    decimal HourlyRate,
    decimal? PeakHourlyRate,
    bool IsActive,
    int SortOrder,
    bool AllowsHalfBooking);

public sealed record UpsertCourtRequest(
    string Name,
    string? Description,
    decimal HourlyRate,
    decimal? PeakHourlyRate,
    bool IsActive,
    int SortOrder,
    bool AllowsHalfBooking = true);

public sealed record HallSettingsDto(
    string Name,
    string TimeZoneId,
    TimeOnly OpenTime,
    TimeOnly CloseTime,
    int SlotMinutes,
    int MinBookingMinutes,
    int CancellationHours,
    bool RequiresApproval,
    TimeOnly? PeakStart,
    TimeOnly? PeakEnd);

public sealed record UpdateHallSettingsRequest(
    string Name,
    TimeOnly OpenTime,
    TimeOnly CloseTime,
    int SlotMinutes,
    int MinBookingMinutes,
    int CancellationHours,
    bool RequiresApproval,
    TimeOnly? PeakStart,
    TimeOnly? PeakEnd);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
