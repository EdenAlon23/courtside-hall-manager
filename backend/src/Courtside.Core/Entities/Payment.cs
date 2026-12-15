using Courtside.Core.Enums;

namespace Courtside.Core.Entities;

public sealed class Payment
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Booking? Booking { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTimeOffset PaidAt { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string? Reference { get; set; }
}
