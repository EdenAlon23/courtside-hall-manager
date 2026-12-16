namespace Courtside.Core.Entities;

public sealed class Court
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal? PeakHourlyRate { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>False for a court that is already small (a half court): it can only be booked whole.</summary>
    public bool AllowsHalfBooking { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
