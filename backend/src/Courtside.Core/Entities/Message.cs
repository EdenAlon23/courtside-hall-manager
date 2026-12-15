using Courtside.Core.Enums;

namespace Courtside.Core.Entities;

public sealed class Message
{
    public Guid Id { get; set; }
    public Guid SenderUserId { get; set; }
    public User? Sender { get; set; }
    public Guid? TeamId { get; set; }
    public Team? Team { get; set; }
    public string? Subject { get; set; }
    public required string Body { get; set; }
    public bool IsAiAssisted { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<MessageRecipient> Recipients { get; } = [];
}

/// <summary>
/// One row per (player, channel). Doubles as the transactional outbox: rows are written in the same transaction
/// as the message (status Queued) and a background worker delivers them, so a crash never loses a message.
/// </summary>
public sealed class MessageRecipient
{
    public const int MaxAttempts = 5;

    public Guid Id { get; set; }
    public Guid MessageId { get; set; }
    public Message? Message { get; set; }
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public NotificationChannel Channel { get; set; }

    /// <summary>Phone/e-mail captured at send time, so later roster edits do not rewrite delivery history.</summary>
    public string? Destination { get; set; }

    public DeliveryStatus Status { get; set; }
    public int Attempts { get; set; }

    /// <summary>When the worker may (re)try. While Sending, it is a lease: a crashed worker's rows become claimable again after it passes.</summary>
    public DateTimeOffset NextAttemptAt { get; set; }

    public string? ProviderMessageId { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
