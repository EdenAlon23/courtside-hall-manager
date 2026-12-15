using Courtside.Core.Enums;

namespace Courtside.Core.Abstractions;

public sealed record OutgoingNotification(Guid RecipientId, NotificationChannel Channel, string? Destination, string? Subject, string Body);

public sealed record SendResult(bool Success, bool Delivered, string? ProviderMessageId, string? Error)
{
    public static SendResult Ok(string providerId, bool delivered) => new(true, delivered, providerId, null);

    public static SendResult Fail(string error) => new(false, false, null, error);
}

/// <summary>
/// One implementation per channel, chosen by configuration. The demo registers the simulated SMS/WhatsApp/e-mail senders,
/// production would register Twilio/Resend ones; business logic does not change (Dependency Inversion).
/// </summary>
public interface INotificationSender
{
    NotificationChannel Channel { get; }

    Task<SendResult> SendAsync(OutgoingNotification notification, CancellationToken ct);
}
