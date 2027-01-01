using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Nba;
using Courtside.Services.Teams;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Stats;

public interface IStatsService
{
    Task<IReadOnlyList<TeamGameDto>> ListGamesAsync(CurrentUser user, Guid teamId, CancellationToken ct);
    Task<TeamGameDto> RecordGameAsync(CurrentUser user, Guid teamId, RecordGameRequest request, CancellationToken ct);
    Task DeleteGameAsync(CurrentUser user, Guid teamId, Guid gameId, CancellationToken ct);

    /// <summary>The players table: every player and team the caller can see, with averages and closest NBA matches.</summary>
    Task<TwinsResponse> GetTwinsAsync(CurrentUser user, CancellationToken ct);
}

/// <summary>
/// Box scores and NBA comparisons. Who sees what follows the Teams page: the admin all teams, a coach their teams,
/// a player the teams they play in. Only the team's coach or the admin records or deletes games.
/// Stat lines carry names and numbers only (no phones), so roster members may read them.
/// </summary>
internal sealed class StatsService(
    ITeamRepository teams,
    IPlayerRepository players,
    IGameRepository games,
    IUnitOfWork unitOfWork,
    IClock clock,
    INbaDataService nba,
    IValidator<RecordGameRequest> validator) : IStatsService
{
    private const int MatchesPerPlayer = 3;
    private const int MatchesPerTeam = 3;

    public async Task<IReadOnlyList<TeamGameDto>> ListGamesAsync(CurrentUser user, Guid teamId, CancellationToken ct)
    {
        await GetVisibleTeamAsync(user, teamId, ct);
        var roster = await players.GetRosterAsync(teamId, ct);
        var jerseys = roster.ToDictionary(m => m.PlayerId, m => m.JerseyNumber);
        return [.. (await games.ListByTeamAsync(teamId, 100, ct)).Select(g => ToDto(g, jerseys))];
    }

    public async Task<TeamGameDto> RecordGameAsync(CurrentUser user, Guid teamId, RecordGameRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var team = await teams.GetByIdAsync(teamId, ct);
        if (team is null || !user.CanManage(team))
        {
            throw new NotFoundException(nameof(Team), teamId);
        }

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.UtcNow, clock.HallTimeZone).DateTime);
        if (request.PlayedOn > today)
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["playedOn"] = [ServerText.Localize("The game date can't be in the future.")],
            });
        }

        // Every line must belong to a player on this team's roster (no stats for strangers or other teams' players).
        var roster = (await players.GetRosterAsync(teamId, ct)).ToDictionary(m => m.PlayerId);
        var unknown = request.Lines.Where(l => !roster.ContainsKey(l.PlayerId)).Select(l => l.PlayerId).ToList();
        if (unknown.Count > 0)
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["lines"] = [ServerText.Localize("Every player must be on the team's roster.")],
            });
        }

        var game = new TeamGame
        {
            Id = Guid.CreateVersion7(),
            TeamId = teamId,
            PlayedOn = request.PlayedOn,
            Opponent = string.IsNullOrWhiteSpace(request.Opponent) ? null : request.Opponent.Trim(),
            TeamScore = request.TeamScore,
            OpponentScore = request.OpponentScore,
            CreatedByUserId = user.UserId,
            CreatedAt = clock.UtcNow,
        };
        foreach (var l in request.Lines)
        {
            game.Lines.Add(new PlayerGameStat
            {
                GameId = game.Id,
                PlayerId = l.PlayerId,
                Minutes = l.Minutes,
                Points = l.Points,
                Rebounds = l.Rebounds,
                Assists = l.Assists,
                Steals = l.Steals,
                Blocks = l.Blocks,
                Turnovers = l.Turnovers,
                FieldGoalsMade = l.FieldGoalsMade,
                FieldGoalsAttempted = l.FieldGoalsAttempted,
                ThreePointersMade = l.ThreePointersMade,
                ThreePointersAttempted = l.ThreePointersAttempted,
                FreeThrowsMade = l.FreeThrowsMade,
                FreeThrowsAttempted = l.FreeThrowsAttempted,
            });
        }
        await unitOfWork.ExecuteSeriallyAsync(async opCt =>
        {
            // Under the team's lock a double click's second request sees the first one's game.
            await teams.LockAsync(teamId, opCt);
            if ((await games.ListOnDayAsync(teamId, game.PlayedOn, opCt)).Any(g => IsSameGame(g, game)))
            {
                throw new ConflictException(ServerText.DuplicateGame);
            }
            games.Add(game);
        }, ct);

        // The roster was read without tracking, so names come from it rather than from a navigation EF would try to insert.
        var dto = ToDto(game, roster.ToDictionary(r => r.Key, r => r.Value.JerseyNumber));
        return dto with { Lines = [.. dto.Lines.Select(l => l with { PlayerName = roster[l.PlayerId].Player!.FullName })] };
    }

    /// <summary>Same opponent, score and box score on one day: the form was sent twice. Two games on a day differ somewhere.</summary>
    private static bool IsSameGame(TeamGame a, TeamGame b) =>
        a.Opponent == b.Opponent && a.TeamScore == b.TeamScore && a.OpponentScore == b.OpponentScore
        && a.Lines.Count == b.Lines.Count
        && a.Lines.ToDictionary(l => l.PlayerId, StatMath.ToInput) is var lines
        && b.Lines.All(l => lines.TryGetValue(l.PlayerId, out var stats) && stats == StatMath.ToInput(l));

    public async Task DeleteGameAsync(CurrentUser user, Guid teamId, Guid gameId, CancellationToken ct)
    {
        var team = await teams.GetByIdAsync(teamId, ct);
        if (team is null || !user.CanManage(team))
        {
            throw new NotFoundException(nameof(Team), teamId);
        }
        var game = await games.GetAsync(teamId, gameId, ct) ?? throw new NotFoundException(nameof(TeamGame), gameId);
        games.Remove(game);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<TwinsResponse> GetTwinsAsync(CurrentUser user, CancellationToken ct)
    {
        var visible = await ListVisibleTeamsAsync(user, ct);
        var teamIds = visible.Select(t => t.Id).ToArray();
        var snapshotTask = nba.GetSnapshotAsync(ct);
        var lines = teamIds.Length == 0 ? [] : await games.ListLinesAsync(teamIds, ct);
        var members = teamIds.Length == 0 ? [] : await games.ListMembersAsync(teamIds, ct);
        var snapshot = await snapshotTask;
        var teamById = visible.ToDictionary(t => t.Id);

        var playerRows = members
            .GroupBy(m => m.PlayerId)
            .Select(g =>
            {
                var first = g.First();
                var profile = StatMath.PlayerProfile(lines.Where(l => l.PlayerId == g.Key));
                var matches = snapshot is null ? [] : NbaSimilarity.MatchPlayers(profile, snapshot.Players, MatchesPerPlayer)
                    .Select(m => new NbaPlayerMatchDto(m.Player.Id, m.Player.Name, m.Player.TeamAbbreviation, m.Player.TeamName,
                        m.Player.Position, m.Similarity, StatMath.ToAverages(m.Player.Stats)))
                    .ToList();
                return new PlayerTwinDto(
                    g.Key,
                    first.Player!.FullName,
                    g.Select(m => m.JerseyNumber).FirstOrDefault(j => j is not null),
                    [.. g.Select(m => teamById[m.TeamId]).Select(t => new TeamRefDto(t.Id, t.Name, t.Color))],
                    StatMath.ToAverages(profile),
                    matches);
            })
            .OrderByDescending(p => p.Averages.Games > 0)
            .ThenByDescending(p => p.Averages.Points)
            .ThenBy(p => p.FullName, StringComparer.Ordinal)
            .ToList();

        var teamRows = visible
            .Select(t =>
            {
                var profile = StatMath.TeamProfile(lines.Where(l => l.Game!.TeamId == t.Id));
                var matches = snapshot is null ? [] : NbaSimilarity.MatchTeams(profile, snapshot.Teams, MatchesPerTeam)
                    .Select(m => new NbaTeamMatchDto(m.Team.Abbreviation, m.Team.Name, m.Team.Color, m.Team.Record, m.Similarity,
                        StatMath.ToAverages(m.Team.Stats)))
                    .ToList();
                return new TeamTwinDto(t.Id, t.Name, t.Color, t.ImageUpdatedAt, StatMath.ToAverages(profile), matches);
            })
            .ToList();

        return new TwinsResponse(playerRows, teamRows, snapshot is not null, snapshot?.Season, snapshot?.FetchedAt);
    }

    private async Task<IReadOnlyList<Team>> ListVisibleTeamsAsync(CurrentUser user, CancellationToken ct) =>
        user.Role switch
        {
            UserRole.Admin => await teams.ListAsync(false, null, null, demoOnly: user.IsSharedDemo, ct),
            UserRole.Coach => await teams.ListAsync(false, user.UserId, null, demoOnly: user.IsSharedDemo, ct),
            _ => await teams.ListAsync(false, null, user.UserId, demoOnly: false, ct),
        };

    private async Task GetVisibleTeamAsync(CurrentUser user, Guid teamId, CancellationToken ct)
    {
        if (!(await ListVisibleTeamsAsync(user, ct)).Any(t => t.Id == teamId))
        {
            throw new NotFoundException(nameof(Team), teamId);
        }
    }

    private static TeamGameDto ToDto(TeamGame g, IReadOnlyDictionary<Guid, short?> jerseys) =>
        new(
            g.Id,
            g.TeamId,
            g.PlayedOn,
            g.Opponent,
            g.TeamScore ?? g.Lines.Sum(l => l.Points),
            g.OpponentScore,
            [.. g.Lines
                .Select(l => new GameLineDto(l.PlayerId, l.Player?.FullName ?? "", jerseys.GetValueOrDefault(l.PlayerId), StatMath.ToInput(l)))
                .OrderByDescending(l => l.Stats.Points)]);
}

internal sealed class RecordGameRequestValidator : AbstractValidator<RecordGameRequest>
{
    public RecordGameRequestValidator()
    {
        RuleFor(r => r.Opponent).MaximumLength(TeamGame.MaxOpponentLength);
        RuleFor(r => r.TeamScore).InclusiveBetween((short)0, (short)300);
        RuleFor(r => r.OpponentScore).InclusiveBetween((short)0, (short)300);
        RuleFor(r => r.PlayedOn).GreaterThan(new DateOnly(2000, 1, 1));
        RuleFor(r => r.Lines).NotEmpty().Must(l => l.Count <= 25)
            .WithMessage(_ => ServerText.Localize("At most 25 players per game."));
        RuleFor(r => r.Lines).Must(l => l.Select(x => x.PlayerId).Distinct().Count() == l.Count)
            .WithMessage(_ => ServerText.Localize("Each player can appear once per game."));
        RuleForEach(r => r.Lines).SetValidator(new StatLineValidator());
        RuleFor(r => r.Lines)
            .Must((r, lines) => r.TeamScore is not { } score || lines.Sum(l => (int)l.Points) <= score)
            .WithName("teamScore")
            .WithMessage(_ => ServerText.Localize(ServerText.PointsExceedScore));
    }
}

internal sealed class StatLineValidator : AbstractValidator<StatLineInput>
{
    public StatLineValidator()
    {
        RuleFor(l => l.Minutes).InclusiveBetween((short)0, (short)60);
        RuleFor(l => l.Points).InclusiveBetween((short)0, (short)150);
        RuleFor(l => l.Rebounds).InclusiveBetween((short)0, (short)80);
        RuleFor(l => l.Assists).InclusiveBetween((short)0, (short)80);
        RuleFor(l => l.Steals).InclusiveBetween((short)0, (short)50);
        RuleFor(l => l.Blocks).InclusiveBetween((short)0, (short)50);
        RuleFor(l => l.Turnovers).InclusiveBetween((short)0, (short)50);
        RuleFor(l => l.FieldGoalsAttempted).InclusiveBetween((short)0, (short)120);
        RuleFor(l => l.ThreePointersAttempted).InclusiveBetween((short)0, (short)80);
        RuleFor(l => l.FreeThrowsAttempted).InclusiveBetween((short)0, (short)80);
        RuleFor(l => l.FieldGoalsMade).GreaterThanOrEqualTo((short)0).Must((l, made) => made <= l.FieldGoalsAttempted)
            .WithMessage(_ => ServerText.Localize("Made shots can't exceed attempts."));
        RuleFor(l => l.ThreePointersMade).GreaterThanOrEqualTo((short)0).Must((l, made) => made <= l.ThreePointersAttempted)
            .WithMessage(_ => ServerText.Localize("Made shots can't exceed attempts."));
        RuleFor(l => l.FreeThrowsMade).GreaterThanOrEqualTo((short)0).Must((l, made) => made <= l.FreeThrowsAttempted)
            .WithMessage(_ => ServerText.Localize("Made shots can't exceed attempts."));
        RuleFor(l => l).Must(l => l.ThreePointersAttempted <= l.FieldGoalsAttempted && l.ThreePointersMade <= l.FieldGoalsMade)
            .WithName("threePointers")
            .WithMessage(_ => ServerText.Localize("Three-pointers are part of the field goals."));
        // When the shots are recorded, points must add up (2 per field goal, +1 per three, 1 per free throw).
        RuleFor(l => l).Must(l => l.FieldGoalsAttempted + l.FreeThrowsAttempted == 0 ||
                                  l.Points == 2 * l.FieldGoalsMade + l.ThreePointersMade + l.FreeThrowsMade)
            .WithName("points")
            .WithMessage(_ => ServerText.Localize("Points don't match the made shots."));
    }
}
