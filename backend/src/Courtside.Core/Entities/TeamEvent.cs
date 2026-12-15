using Courtside.Core.Enums;

namespace Courtside.Core.Entities;

public sealed class TeamEvent
{
    public Guid Id { get; set; }
    public Guid TeamId { get; set; }
    public Team? Team { get; set; }

    /// <summary>Set when the event was created from a court booking (D2), so cancelling the booking can cancel the event.</summary>
    public Guid? BookingId { get; set; }

    public TeamEventType Type { get; set; }
    public required string Title { get; set; }
    public DateTimeOffset StartUtc { get; set; }
    public DateTimeOffset EndUtc { get; set; }
    public string? Location { get; set; }
    public bool IsCancelled { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<EventRsvp> Rsvps { get; } = [];
}

public sealed class EventRsvp
{
    public Guid EventId { get; set; }
    public TeamEvent? Event { get; set; }
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public RsvpStatus Status { get; set; }
    public DateTimeOffset RespondedAt { get; set; }
}
