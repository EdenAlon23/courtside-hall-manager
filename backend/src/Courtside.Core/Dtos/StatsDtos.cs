namespace Courtside.Core.Dtos;

/// <summary>One player's box score as the coach types it.</summary>
public sealed record StatLineInput(
    Guid PlayerId,
    short Minutes,
    short Points,
    short Rebounds,
    short Assists,
    short Steals,
    short Blocks,
    short Turnovers,
    short FieldGoalsMade,
    short FieldGoalsAttempted,
    short ThreePointersMade,
    short ThreePointersAttempted,
    short FreeThrowsMade,
    short FreeThrowsAttempted);

public sealed record RecordGameRequest(DateOnly PlayedOn, string? Opponent, short? TeamScore, short? OpponentScore, IReadOnlyList<StatLineInput> Lines);

public sealed record GameLineDto(Guid PlayerId, string PlayerName, short? JerseyNumber, StatLineInput Stats);

public sealed record TeamGameDto(
    Guid Id,
    Guid TeamId,
    DateOnly PlayedOn,
    string? Opponent,
    int TeamScore,
    short? OpponentScore,
    IReadOnlyList<GameLineDto> Lines);

/// <summary>Per-game averages. Shooting percentages are 0-100, or null when there were no attempts.</summary>
public sealed record StatAveragesDto(
    int Games,
    double Minutes,
    double Points,
    double Rebounds,
    double Assists,
    double Steals,
    double Blocks,
    double Turnovers,
    double? FieldGoalPct,
    double? ThreePointPct,
    double? FreeThrowPct);

/// <summary>An NBA player and how close (0-100) a local player's profile is to theirs.</summary>
public sealed record NbaPlayerMatchDto(
    long NbaId,
    string Name,
    string TeamAbbreviation,
    string TeamName,
    string? Position,
    double Similarity,
    StatAveragesDto Stats);

public sealed record NbaTeamMatchDto(
    string Abbreviation,
    string Name,
    string? Color,
    string? Record,
    double Similarity,
    StatAveragesDto Stats);

public sealed record PlayerTwinDto(
    Guid PlayerId,
    string FullName,
    short? JerseyNumber,
    IReadOnlyList<TeamRefDto> Teams,
    StatAveragesDto Averages,
    IReadOnlyList<NbaPlayerMatchDto> Matches);

public sealed record TeamRefDto(Guid Id, string Name, string Color);

public sealed record TeamTwinDto(
    Guid TeamId,
    string Name,
    string Color,
    DateTimeOffset? ImageUpdatedAt,
    StatAveragesDto Averages,
    IReadOnlyList<NbaTeamMatchDto> Matches);

/// <summary>The players table: each local player and team with their closest NBA counterparts.</summary>
public sealed record TwinsResponse(
    IReadOnlyList<PlayerTwinDto> Players,
    IReadOnlyList<TeamTwinDto> Teams,
    bool NbaAvailable,
    string? NbaSeason,
    DateTimeOffset? NbaUpdatedAt);

public sealed record NbaScoreTeamDto(string Abbreviation, string Name, string? Color, int? Score, bool Winner);

/// <summary>A game on the NBA scoreboard. State is "pre", "in" or "post".</summary>
public sealed record NbaGameDto(string Id, DateTimeOffset StartUtc, string State, string Detail, NbaScoreTeamDto Home, NbaScoreTeamDto Away);

public sealed record NbaScoreboardDto(IReadOnlyList<NbaGameDto> Games, bool Available, DateTimeOffset FetchedAt);
