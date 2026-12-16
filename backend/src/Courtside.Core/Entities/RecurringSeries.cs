using Courtside.Core.Enums;

namespace Courtside.Core.Entities;

/// <summary>A weekly fixed slot ("every Tuesday 20:00 for 2 hours"). Each occurrence is a normal <see cref="Booking"/> row.</summary>
public sealed class RecurringSeries
{
    public Guid Id { get; set; }
    public Guid CourtId { get; set; }
    public Guid? TeamId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly LocalStartTime { get; set; }
    public int DurationMinutes { get; set; }
    public CourtArea Area { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
