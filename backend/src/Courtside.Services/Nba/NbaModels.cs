namespace Courtside.Services.Nba;

/// <summary>
/// Season totals expressed per game, the common shape for an NBA player, an NBA team, a local player or a local team.
/// Percentages are 0-100 and null when there were no attempts (or the source did not report them).
/// </summary>
public sealed record StatProfile(
    int Games,
    double Minutes,
    double Points,
    double Rebounds,
    double Assists,
    double Steals,
    double Blocks,
    double Turnovers,
    double FieldGoalsAttempted,
    double ThreePointersAttempted,
    double FreeThrowsAttempted,
    double? FieldGoalPct,
    double? ThreePointPct,
    double? FreeThrowPct);

public sealed record NbaPlayer(long Id, string Name, string TeamAbbreviation, string TeamName, string? Position, StatProfile Stats);

public sealed record NbaTeam(string Id, string Abbreviation, string Name, string? Color, string? Record, StatProfile Stats);

/// <summary>One refresh of league-wide data, cached server-side.</summary>
public sealed record NbaSnapshot(string Season, DateTimeOffset FetchedAt, IReadOnlyList<NbaPlayer> Players, IReadOnlyList<NbaTeam> Teams);
