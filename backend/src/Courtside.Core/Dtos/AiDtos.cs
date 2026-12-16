using Courtside.Core.Enums;

namespace Courtside.Core.Dtos;

public sealed record ParseBookingRequest(string Text);

/// <summary>What a booking would look like if confirmed: price, initial status and whether the slot is free.</summary>
public sealed record BookingPreviewDto(
    Guid CourtId,
    string CourtName,
    CourtArea Area,
    Guid? TeamId,
    string? TeamName,
    DateTime StartLocal,
    DateTime EndLocal,
    int DurationMinutes,
    decimal Price,
    BookingStatus InitialStatus,
    bool IsAvailable,
    IReadOnlyList<BookingAlternativeDto> Alternatives);

/// <summary>
/// The assistant's suggestion. Nothing is saved: the client shows it and only the user's "confirm" calls POST /bookings (BR-08).
/// <see cref="Issues"/> lists what the server rejected (outside opening hours, in the past, ...).
/// </summary>
public sealed record BookingProposalDto(
    bool IsComplete,
    string? ClarificationQuestion,
    Guid? CourtId,
    Guid? TeamId,
    DateOnly? Date,
    string? StartTime,
    int? DurationMinutes,
    double Confidence,
    BookingPreviewDto? Preview,
    IReadOnlyList<string> Issues,
    AiQuotaDto Quota);

public sealed record DraftMessageRequest(Guid? TeamId, string Intent, MessageTone Tone);

public sealed record MessageDraftDto(string? Subject, string Body, AiQuotaDto Quota);

public sealed record AiQuotaDto(int Used, int Limit, bool IsLiveModel);
