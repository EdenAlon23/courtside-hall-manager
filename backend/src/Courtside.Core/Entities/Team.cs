namespace Courtside.Core.Entities;

/// <summary>
/// A team that rents courts. S2 needs only the coach link (bookings belong to a team and BR-05 limits a coach to their own teams);
/// rosters, players and messaging arrive in S3.
/// </summary>
public sealed class Team
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public Guid CoachUserId { get; set; }
    public User? Coach { get; set; }
    public string? AgeGroup { get; set; }

    /// <summary>Hex color (#RRGGBB) used for the team's blocks in the calendar.</summary>
    public string Color { get; set; } = "#F97316";

    public bool IsActive { get; set; } = true;

    /// <summary>When the team image last changed; null when there is none. Clients use it to version the image URL.</summary>
    public DateTimeOffset? ImageUpdatedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
