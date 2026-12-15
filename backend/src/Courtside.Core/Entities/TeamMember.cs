using Courtside.Core.Enums;

namespace Courtside.Core.Entities;

/// <summary>Join entity for the Team-Player many-to-many, carrying roster data (jersey, captain).</summary>
public sealed class TeamMember
{
    public Guid TeamId { get; set; }
    public Team? Team { get; set; }
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public short? JerseyNumber { get; set; }
    public MemberRole Role { get; set; } = MemberRole.Player;
    public DateTimeOffset JoinedAt { get; set; }
}
