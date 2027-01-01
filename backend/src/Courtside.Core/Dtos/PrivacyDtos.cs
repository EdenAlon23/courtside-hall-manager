using Courtside.Core.Enums;

namespace Courtside.Core.Dtos;

/// <summary>Deleting an account asks for the password again, so a stolen session alone cannot erase it.</summary>
public sealed record DeleteAccountRequest(string Password);

/// <summary>Everything the system holds about the signed-in user (right of access, section 13; GDPR art. 15/20).</summary>
public sealed record MyDataExportDto(
    DateTimeOffset GeneratedAt,
    ExportProfileDto Profile,
    IReadOnlyList<ExportPlayerCardDto> PlayerCards,
    IReadOnlyList<ExportBookingDto> Bookings,
    IReadOnlyList<ExportMessageDto> MessagesSent,
    IReadOnlyList<ExportMessageDto> MessagesReceived,
    IReadOnlyList<ExportRsvpDto> Rsvps,
    int AiRequests);

public sealed record ExportProfileDto(
    Guid Id,
    string FullName,
    string Email,
    string? Phone,
    UserRole Role,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset? PrivacyAcceptedAt);

public sealed record ExportPlayerCardDto(
    Guid Id,
    string FullName,
    string Phone,
    string? Email,
    DateOnly? BirthDate,
    string? GuardianName,
    string? GuardianPhone,
    bool ConsentMessaging,
    DateTimeOffset? ConsentAt,
    ConsentGivenBy? ConsentGivenBy,
    IReadOnlyList<string> Teams);

public sealed record ExportBookingDto(
    Guid Id, string Court, string? Team, DateTimeOffset StartUtc, DateTimeOffset EndUtc, BookingStatus Status, decimal Price, string? Notes, string? CancellationReason);

public sealed record ExportMessageDto(DateTimeOffset At, string? Team, string? Subject, string Body);

public sealed record ExportRsvpDto(string Event, DateTimeOffset StartUtc, RsvpStatus Status);

/// <summary>Row counts removed by one retention run.</summary>
public sealed record RetentionResult(int RefreshTokens, int Messages, int AiUsageLogs, int OrphanPlayers, int AuditLogs = 0);

/// <summary>One audit row for the admin view, with the actor's current display name (null for anonymous/system).</summary>
public sealed record AuditEntryDto(long Id, DateTimeOffset OccurredAt, Guid? UserId, string? UserName, string Action, string EntityType, string? EntityId, string? IpAddress, string? Details);

public sealed record AuditQuery(string? Action, Guid? UserId, DateTimeOffset? FromUtc, DateTimeOffset? ToUtc, int Page, int PageSize);
