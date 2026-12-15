namespace Courtside.Core.Enums;

public enum MemberRole : short
{
    Player = 1,
    Captain = 2,
}

public enum TeamEventType : short
{
    Practice = 1,
    Game = 2,
    Other = 3,
}

public enum RsvpStatus : short
{
    Going = 1,
    NotGoing = 2,
    Maybe = 3,
}

/// <summary>Delivery channels. A message picks one or more; each (recipient, channel) pair is one outbox row.</summary>
public enum NotificationChannel : short
{
    InApp = 1,
    Sms = 2,
    WhatsApp = 3,
    Email = 4,
}

public enum DeliveryStatus : short
{
    Queued = 1,
    Sending = 2,
    Sent = 3,
    Delivered = 4,
    Failed = 5,
    Skipped = 6,
}
