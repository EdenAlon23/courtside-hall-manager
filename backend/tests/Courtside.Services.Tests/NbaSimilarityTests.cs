using System.Text.Json;

using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Services.Nba;
using Courtside.Services.Stats;

namespace Courtside.Services.Tests;

public sealed class NbaSimilarityTests
{
    private static StatProfile Profile(double pts, double reb, double ast, double threeA, double fgA = 15, double min = 30, double? three = 36) =>
        new(20, min, pts, reb, ast, 1, 0.5, 2, fgA, threeA, 4, 47, three, 78);

    private static List<NbaPlayer> League() =>
    [
        new(1, "Big Man", "AAA", "A", "C", Profile(16, 12, 2, 0.3, three: null)),
        new(2, "Sniper", "BBB", "B", "G", Profile(18, 3, 2, 9, three: 41)),
        new(3, "Point God", "CCC", "C", "G", Profile(14, 4, 10, 4)),
        new(4, "Wing", "DDD", "D", "F", Profile(15, 6, 3, 5)),
        new(5, "Bench", "EEE", "E", "G", Profile(7, 3, 2, 2, fgA: 7, min: 15)),
    ];

    [Fact]
    public void IdenticalProfile_Is100_AndRanksFirst()
    {
        var league = League();
        var matches = NbaSimilarity.MatchPlayers(league[2].Stats, league, 3);
        Assert.Equal("Point God", matches[0].Player.Name);
        Assert.Equal(100, matches[0].Similarity);
        Assert.True(matches[1].Similarity < 100);
        Assert.Equal(3, matches.Count);
    }

    [Fact]
    public void ComparesPer36_SoAShortMinutesCopyStillMatches()
    {
        // Same production rate as "Point God" but in 15 minutes: per-36 the profile is identical.
        var halfMinutes = new StatProfile(20, 15, 7, 2, 5, 0.5, 0.25, 1, 7.5, 2, 2, 47, 36, 78);
        Assert.Equal("Point God", NbaSimilarity.MatchPlayers(halfMinutes, League(), 1)[0].Player.Name);
    }

    [Fact]
    public void BigMan_MatchesBigMan_EvenWithoutThreePointShots()
    {
        var local = Profile(14, 11, 1.5, 0, three: null);
        Assert.Equal("Big Man", NbaSimilarity.MatchPlayers(local, League(), 1)[0].Player.Name);
    }

    [Fact]
    public void NoGames_NoMatches()
    {
        var empty = new StatProfile(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, null, null);
        Assert.Empty(NbaSimilarity.MatchPlayers(empty, League(), 3));
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 60.7)]
    [InlineData(2, 13.5)]
    public void Similarity_FromDistance(double distance, double expected) => Assert.Equal(expected, NbaSimilarity.ToSimilarity(distance));

    [Fact]
    public void Teams_ArePaceFree()
    {
        var a = new NbaTeam("1", "AAA", "A", null, null, new StatProfile(20, 48, 110, 44, 26, 8, 5, 13, 88, 35, 22, 47, 36, 78));
        var b = new NbaTeam("2", "BBB", "B", null, null, new StatProfile(20, 48, 110, 50, 20, 6, 4, 15, 90, 28, 25, 45, 34, 75));
        var c = new NbaTeam("3", "CCC", "C", null, null, new StatProfile(20, 48, 116, 45, 29, 9, 6, 12, 87, 40, 20, 49, 38, 80));
        // Half the volume of team A (a short youth game), same ratios and percentages.
        var local = new StatProfile(4, 0, 55, 22, 13, 4, 2.5, 6.5, 44, 17.5, 11, 47, 36, 78);
        var match = NbaSimilarity.MatchTeams(local, [a, b, c], 1).Single();
        Assert.Equal("AAA", match.Team.Abbreviation);
        Assert.Equal(100, match.Similarity);
    }
}

public sealed class StatMathTests
{
    private static PlayerGameStat Line(Guid game, short fgm, short fga, short pts) =>
        new() { GameId = game, PlayerId = Guid.Empty, Minutes = 20, Points = pts, FieldGoalsMade = fgm, FieldGoalsAttempted = fga };

    [Fact]
    public void Percentages_AreFromTotals_NotAveragedPerGame()
    {
        // 1/1 and 1/9: the average of percentages would be 55.6%, the real rate is 2/10 = 20%.
        var g1 = Guid.NewGuid();
        var g2 = Guid.NewGuid();
        var profile = StatMath.PlayerProfile([Line(g1, 1, 1, 2), Line(g2, 1, 9, 2)]);
        Assert.Equal(20, profile.FieldGoalPct);
        Assert.Equal(2, profile.Games);
        Assert.Null(profile.ThreePointPct);
        Assert.Equal(2, profile.Points);
    }

    [Fact]
    public void TeamProfile_SumsEachGameThenAverages()
    {
        var g1 = Guid.NewGuid();
        var g2 = Guid.NewGuid();
        var profile = StatMath.TeamProfile([Line(g1, 5, 10, 10), Line(g1, 5, 10, 10), Line(g2, 10, 20, 20)]);
        Assert.Equal(2, profile.Games);
        Assert.Equal(20, profile.Points);
        Assert.Equal(50, profile.FieldGoalPct);
    }
}

public sealed class RecordGameValidatorTests
{
    private static StatLineInput Line(short pts, short fgm = 4, short fga = 8, short tpm = 1, short tpa = 3, short ftm = 1, short fta = 2) =>
        new(Guid.NewGuid(), 25, pts, 3, 2, 1, 0, 1, fgm, fga, tpm, tpa, ftm, fta);

    private static bool Valid(params StatLineInput[] lines) =>
        new RecordGameRequestValidator().Validate(new RecordGameRequest(new DateOnly(2026, 12, 1), null, null, null, lines)).IsValid;

    [Fact]
    public void PointsMustMatchShots() => Assert.True(Valid(Line(2 * 4 + 1 + 1)));

    [Fact]
    public void WrongPointsAreRejected() => Assert.False(Valid(Line(20)));

    [Fact]
    public void PointsWithoutShotDetailAreAllowed() => Assert.True(Valid(Line(12, 0, 0, 0, 0, 0, 0)));

    [Fact]
    public void ThreesAreSubsetOfFieldGoals() => Assert.False(Valid(Line(9, fgm: 2, fga: 2, tpm: 3, tpa: 3, ftm: 0, fta: 0)));

    [Fact]
    public void EmptyGameIsRejected() => Assert.False(Valid());
}

public sealed class EspnParsingTests
{
    [Fact]
    public void ParseAthletes_UsesNamesArrays()
    {
        const string json = """
        {
          "requestedSeason": { "displayName": "2026-27" },
          "categories": [
            { "name": "general", "names": ["avgMinutes", "gamesPlayed", "avgRebounds"] },
            { "name": "offensive", "names": ["avgPoints", "avgAssists", "fieldGoalPct", "avgFieldGoalsAttempted", "avgTurnovers"] },
            { "name": "defensive", "names": ["avgBlocks", "avgSteals"] }
          ],
          "athletes": [
            { "athlete": { "id": "3112335", "displayName": "Test Star", "teamShortName": "DEN", "teamName": "Nuggets", "position": { "abbreviation": "C" } },
              "categories": [
                { "name": "general", "values": [35.1, 60, 12.4] },
                { "name": "offensive", "values": [27.2, 9.8, 58.1, 19.5, 3.1] },
                { "name": "defensive", "values": [0.8, 1.4] }
              ] },
            { "athlete": { "id": "not-a-number", "displayName": "Bad Id" }, "categories": [] }
          ]
        }
        """;
        using var doc = JsonDocument.Parse(json);
        var player = Assert.Single(EspnNbaDataService.ParseAthletes(doc.RootElement));
        Assert.Equal(3112335, player.Id);
        Assert.Equal("C", player.Position);
        Assert.Equal("DEN", player.TeamAbbreviation);
        Assert.Equal(27.2, player.Stats.Points);
        Assert.Equal(12.4, player.Stats.Rebounds);
        Assert.Equal(9.8, player.Stats.Assists);
        Assert.Equal(1.4, player.Stats.Steals);
        Assert.Equal(58.1, player.Stats.FieldGoalPct);
        Assert.Null(player.Stats.ThreePointPct); // not reported
        Assert.Equal(60, player.Stats.Games);
    }

    [Fact]
    public void ParseAthletes_FallsBackToKnownPositions()
    {
        const string json = """
        { "athletes": [ { "athlete": { "id": "7", "displayName": "No Names" },
            "categories": [ { "name": "offensive", "values": [20.5, 7, 15, 46.7, 2, 6, 33.3, 4, 5, 80, 5.5, 2.5] },
                            { "name": "general", "values": [50, 32] } ] } ] }
        """;
        using var doc = JsonDocument.Parse(json);
        var player = Assert.Single(EspnNbaDataService.ParseAthletes(doc.RootElement));
        Assert.Equal(20.5, player.Stats.Points);
        Assert.Equal(33.3, player.Stats.ThreePointPct);
        Assert.Equal(5.5, player.Stats.Assists);
        Assert.Equal(32, player.Stats.Minutes);
    }

    [Fact]
    public void ParseTeamStats_ReadsNamedStatsAndRecord()
    {
        const string json = """
        { "team": { "recordSummary": "19-6" },
          "results": { "stats": { "categories": [
            { "name": "offensive", "stats": [ { "name": "avgPoints", "value": 118.2 }, { "name": "fieldGoalPct", "value": 47.976 },
              { "name": "avgFieldGoalsAttempted", "value": 89 }, { "name": "threePointPct", "value": 36.1 },
              { "name": "avgThreePointFieldGoalsAttempted", "value": 38 }, { "name": "avgAssists", "value": 27 } ] },
            { "name": "general", "stats": [ { "name": "avgRebounds", "value": 44.5 }, { "name": "gamesPlayed", "value": 25 } ] } ] } } }
        """;
        using var doc = JsonDocument.Parse(json);
        var team = EspnNbaDataService.ParseTeamStats(doc.RootElement, "13", "LAL", "Los Angeles Lakers", "552583");
        Assert.NotNull(team);
        Assert.Equal("19-6", team.Record);
        Assert.Equal("#552583", team.Color);
        Assert.Equal(118.2, team.Stats.Points);
        Assert.Equal(36.1, team.Stats.ThreePointPct);
        Assert.Equal(44.5, team.Stats.Rebounds);
    }

    [Fact]
    public void ParseScoreboard_ReadsLiveGame()
    {
        const string json = """
        { "events": [ { "id": "401", "date": "2026-12-18T00:00Z",
            "status": { "type": { "state": "in", "shortDetail": "Q3 4:21" } },
            "competitions": [ { "competitors": [
              { "homeAway": "home", "score": "71", "team": { "abbreviation": "IND", "shortDisplayName": "Pacers", "color": "0c2340" } },
              { "homeAway": "away", "score": "68", "team": { "abbreviation": "POR", "shortDisplayName": "Trail Blazers" } } ] } ] } ] }
        """;
        using var doc = JsonDocument.Parse(json);
        var game = Assert.Single(EspnNbaDataService.ParseScoreboard(doc.RootElement));
        Assert.Equal("in", game.State);
        Assert.Equal(71, game.Home.Score);
        Assert.Equal("#0c2340", game.Home.Color);
        Assert.Equal("POR", game.Away.Abbreviation);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.Zero), game.StartUtc);
    }
}
