using Courtside.Core.Abstractions;
using Courtside.Core.Enums;

using Microsoft.Extensions.Logging;

namespace Courtside.Services.Messaging;

/// <summary>In-app delivery is the database row itself, so it is delivered as soon as the worker sees it.</summary>
internal sealed class InAppNotificationSender : INotificationSender
{
    public NotificationChannel Channel => NotificationChannel.InApp;

    public Task<SendResult> SendAsync(OutgoingNotification notification, CancellationToken ct) =>
        Task.FromResult(SendResult.Ok($"inapp-{notification.RecipientId:N}", delivered: true));
}

/// <summary>
/// Demo stand-in for Twilio SMS/WhatsApp and Resend e-mail: nothing leaves the server and no real phone is ever contacted,
/// which keeps the public demo free and safe. It logs a masked destination so the flow is visible in the server logs.
/// </summary>
internal sealed partial class SimulatedNotificationSender(NotificationChannel channel, ILogger<SimulatedNotificationSender> logger) : INotificationSender
{
    public NotificationChannel Channel { get; } = channel;

    public Task<SendResult> SendAsync(OutgoingNotification notification, CancellationToken ct)
    {
        var masked = notification.Destination is { Length: > 4 } d ? $"***{d[^4..]}" : "***";
        LogSimulated(logger, Channel, masked, notification.Body.Length);
        return Task.FromResult(SendResult.Ok($"SIM-{Channel}-{Guid.NewGuid():N}"[..24], delivered: true));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Simulated {Channel} to {Destination} ({Length} chars)")]
    private static partial void LogSimulated(ILogger logger, NotificationChannel channel, string destination, int length);
}
