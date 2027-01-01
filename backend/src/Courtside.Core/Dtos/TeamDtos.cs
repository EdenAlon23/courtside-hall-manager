using Courtside.Core.Enums;

namespace Courtside.Core.Dtos;

public sealed record TeamDetailsDto(
    Guid Id,
    string Name,
    string? AgeGroup,
    string Color,
    bool IsActive,
    Guid CoachUserId,
    string CoachName,
    int PlayerCount,
    bool CanManage,
    DateTimeOffset? ImageUpdatedAt = null);

public sealed record UpsertTeamRequest(string Name, string? AgeGroup, string Color, bool IsActive, Guid? CoachUserId);

/// <param name="ContactHidden">A demo account is looking and the player may be real: the phone is masked, the other contact details are null.</param>
public sealed record RosterEntryDto(
    Guid PlayerId,
    string FullName,
    string PhoneE164,
    string? Email,
    short? JerseyNumber,
    MemberRole Role,
    bool ConsentMessaging,
    bool HasAppAccount,
    string? GuardianName,
    string? GuardianPhoneE164,
    DateOnly? BirthDate,
    IReadOnlyList<string> OtherTeams,
    ConsentGivenBy? ConsentGivenBy = null,
    bool ContactHidden = false);

/// <summary>Adds a new player (details) or an existing one (playerId) to a team.</summary>
public sealed record AddPlayerToTeamRequest(
    Guid? PlayerId,
    string? FullName,
    string? Phone,
    string? Email,
    DateOnly? BirthDate,
    string? GuardianName,
    string? GuardianPhone,
    bool ConsentMessaging,
    short? JerseyNumber,
    MemberRole Role,
    bool PrivacyNoticeGiven = false,
    ConsentGivenBy? ConsentGivenBy = null);

public sealed record UpdatePlayerRequest(
    string FullName,
    string Phone,
    string? Email,
    DateOnly? BirthDate,
    string? GuardianName,
    string? GuardianPhone,
    bool ConsentMessaging,
    ConsentGivenBy? ConsentGivenBy = null);

public sealed record UpdateMembershipRequest(short? JerseyNumber, MemberRole Role);

public sealed record CoachOptionDto(Guid Id, string FullName);

public sealed record TeamEventDto(
    Guid Id,
    Guid TeamId,
    string TeamName,
    string TeamColor,
    Guid? BookingId,
    TeamEventType Type,
    string Title,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    DateTime StartLocal,
    DateTime EndLocal,
    string? Location,
    bool IsCancelled,
    int GoingCount,
    int NotGoingCount,
    int MaybeCount,
    int RosterCount,
    RsvpStatus? MyRsvp);

public sealed record UpsertTeamEventRequest(TeamEventType Type, string Title, DateTime StartLocal, int DurationMinutes, string? Location);

/// <param name="StartUtc">The start the player saw. When it is not the event's start any more, the answer is refused (409).</param>
public sealed record RsvpRequest(RsvpStatus Status, DateTimeOffset? StartUtc = null);

public sealed record EventRsvpRowDto(Guid PlayerId, string FullName, RsvpStatus? Status, DateTimeOffset? RespondedAt);

public sealed record SendMessageRequest(
    Guid? TeamId,
    IReadOnlyList<Guid>? PlayerIds,
    string? Subject,
    string Body,
    IReadOnlyList<NotificationChannel> Channels,
    bool IsAiAssisted);

public sealed record DeliverySummaryDto(int Queued, int Sent, int Delivered, int Failed, int Skipped);

public sealed record MessageDto(
    Guid Id,
    Guid? TeamId,
    string? TeamName,
    string SenderName,
    string? Subject,
    string Body,
    bool IsAiAssisted,
    DateTimeOffset CreatedAt,
    int RecipientCount,
    DeliverySummaryDto Delivery);

public sealed record MessageRecipientDto(
    Guid Id,
    Guid PlayerId,
    string PlayerName,
    NotificationChannel Channel,
    string? Destination,
    DeliveryStatus Status,
    int Attempts,
    string? Error,
    DateTimeOffset? SentAt,
    DateTimeOffset? ReadAt);

public sealed record InboxItemDto(
    Guid Id,
    Guid MessageId,
    string? TeamName,
    string SenderName,
    string? Subject,
    string Body,
    DateTimeOffset CreatedAt,
    bool IsRead);

public sealed record MyTeamDto(Guid TeamId, string TeamName, string Color, string CoachName, string? CoachPhone);

/// <summary>
/// Extension of D3/D4: how a team's players tend to answer RSVPs over a hall-local date range. Only answers given
/// before the event count; the app does not record who actually came.
/// </summary>
public sealed record RsvpReportDto(
    Guid TeamId,
    DateOnly From,
    DateOnly To,
    int EventCount,
    IReadOnlyList<RsvpReportPlayerDto> Players);

public sealed record RsvpReportPlayerDto(
    Guid PlayerId,
    string FullName,
    short? JerseyNumber,
    bool HasAppAccount,
    int EventCount,
    int Going,
    int NotGoing,
    int Maybe,
    int NoAnswer,
    double? GoingRate,
    double? AnswerRate);
