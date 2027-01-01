using Courtside.Core.Enums;

namespace Courtside.Core.Entities;

public sealed class Booking
{
    public Guid Id { get; set; }
    public Guid CourtId { get; set; }
    public Court? Court { get; set; }
    public Guid? TeamId { get; set; }
    public Team? Team { get; set; }
    public Guid BookedByUserId { get; set; }
    public User? BookedBy { get; set; }
    public Guid? SeriesId { get; set; }
    public RecurringSeries? Series { get; set; }

    /// <summary>UTC instants (BR-09). The range is half-open [Start, End), so 20:00-21:00 and 21:00-22:00 do not overlap.</summary>
    public DateTimeOffset StartUtc { get; set; }

    public DateTimeOffset EndUtc { get; set; }

    /// <summary>Full court or one half (BR-01 applies per area: two halves can be booked at the same time).</summary>
    public CourtArea Area { get; set; }

    public BookingStatus Status { get; set; }

    /// <summary>Snapshot computed by the server when the booking is created or moved (BR-04), so later rate changes do not rewrite history.</summary>
    public decimal Price { get; set; }

    public bool IsLateCancellation { get; set; }
    public string? CancellationReason { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Maps to Postgres xmin: optimistic concurrency, so two admins editing the same booking cannot silently overwrite each other.</summary>
    public uint Version { get; set; }

    public ICollection<Payment> Payments { get; } = [];

    public bool IsActive => Status is BookingStatus.Pending or BookingStatus.Confirmed;

    public void Cancel(string? reason, bool isLate, DateTimeOffset now)
    {
        Status = BookingStatus.Cancelled;
        IsLateCancellation = isLate;
        CancellationReason = reason;
        CancelledAt = now;
        UpdatedAt = now;
    }
}
