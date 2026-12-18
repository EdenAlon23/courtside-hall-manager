namespace Courtside.Core.Entities;

/// <summary>
/// One game a team played (league game, friendly or scrimmage), with the box score of each rostered player who took part.
/// The coach records it after the game; the players' averages and their NBA "twins" are computed from these lines.
/// </summary>
public sealed class TeamGame
{
    public const int MaxOpponentLength = 60;

    public Guid Id { get; set; }
    public Guid TeamId { get; set; }
    public Team? Team { get; set; }
    public DateOnly PlayedOn { get; set; }
    public string? Opponent { get; set; }

    /// <summary>Optional final score. When missing, the team's points are the sum of its players' points.</summary>
    public short? TeamScore { get; set; }

    public short? OpponentScore { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<PlayerGameStat> Lines { get; } = [];
}

/// <summary>A player's box score line in one game. Made shots never exceed attempts (checked in the service and by the database).</summary>
public sealed class PlayerGameStat
{
    public Guid GameId { get; set; }
    public TeamGame? Game { get; set; }
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }

    public short Minutes { get; set; }
    public short Points { get; set; }
    public short Rebounds { get; set; }
    public short Assists { get; set; }
    public short Steals { get; set; }
    public short Blocks { get; set; }
    public short Turnovers { get; set; }
    public short FieldGoalsMade { get; set; }
    public short FieldGoalsAttempted { get; set; }
    public short ThreePointersMade { get; set; }
    public short ThreePointersAttempted { get; set; }
    public short FreeThrowsMade { get; set; }
    public short FreeThrowsAttempted { get; set; }
}
