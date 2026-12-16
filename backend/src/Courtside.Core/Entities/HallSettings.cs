namespace Courtside.Core.Entities;

/// <summary>Single-row table with the hall's operating rules (see business rules BR-02, BR-07, BR-09).</summary>
public sealed class HallSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public required string Name { get; set; }
    /// <summary>Street address shown to players, used for the Maps/Waze links. Optional.</summary>
    public string? Address { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Jerusalem";
    public TimeOnly OpenTime { get; set; } = new(7, 0);
    public TimeOnly CloseTime { get; set; } = new(23, 0);
    public int SlotMinutes { get; set; } = 30;
    public int MinBookingMinutes { get; set; } = 60;
    public int CancellationHours { get; set; } = 24;
    public bool RequiresApproval { get; set; }
    public TimeOnly? PeakStart { get; set; } = new(17, 0);
    public TimeOnly? PeakEnd { get; set; } = new(22, 0);
    public DateTimeOffset UpdatedAt { get; set; }
}
