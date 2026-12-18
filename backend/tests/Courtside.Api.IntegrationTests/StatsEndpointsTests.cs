using System.Globalization;
using System.Net;
using System.Net.Http.Json;

namespace Courtside.Api.IntegrationTests;

[Collection(nameof(ApiTestGroup))]
public sealed class StatsEndpointsTests(CourtsideApiFactory factory)
{
    private sealed record TeamBody(Guid Id, string Name, bool CanManage);

    private sealed record RosterBody(Guid PlayerId, string FullName);

    private sealed record LineStats(short Points, short FieldGoalsMade);

    private sealed record LineBody(Guid PlayerId, string PlayerName, LineStats Stats);

    private sealed record GameBody(Guid Id, string? Opponent, int TeamScore, List<LineBody> Lines);

    private sealed record AveragesBody(int Games, double Points, double? FieldGoalPct);

    private sealed record MatchBody(long NbaId, string Name, double Similarity);

    private sealed record PlayerTwinBody(Guid PlayerId, string FullName, AveragesBody Averages, List<MatchBody> Matches);

    private sealed record TeamMatchBody(string Abbreviation, double Similarity);

    private sealed record TeamTwinBody(Guid TeamId, string Name, AveragesBody Averages, List<TeamMatchBody> Matches);

    private sealed record TwinsBody(List<PlayerTwinBody> Players, List<TeamTwinBody> Teams, bool NbaAvailable, string? NbaSeason);

    private sealed record ScoreboardBody(List<object> Games, bool Available);

    private static string Today => DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static object Line(Guid playerId, int fgm = 4, int fga = 9, int tpm = 1, int tpa = 3, int ftm = 2, int fta = 2, int? points = null) => new
    {
        playerId,
        minutes = 24,
        points = points ?? 2 * fgm + tpm + ftm,
        rebounds = 5,
        assists = 3,
        steals = 1,
        blocks = 0,
        turnovers = 2,
        fieldGoalsMade = fgm,
        fieldGoalsAttempted = fga,
        threePointersMade = tpm,
        threePointersAttempted = tpa,
        freeThrowsMade = ftm,
        freeThrowsAttempted = fta,
    };

    private static async Task<(TeamBody Team, List<RosterBody> Roster)> DemoTeamAsync(HttpClient coach)
    {
        var teams = await coach.GetFromJsonAsync<List<TeamBody>>("/api/v1/teams/details");
        var team = teams!.First(t => t.Name.StartsWith("הפועל נוער", StringComparison.Ordinal));
        var roster = await coach.GetFromJsonAsync<List<RosterBody>>($"/api/v1/teams/{team.Id}/players");
        return (team, roster!);
    }

    [Fact]
    public async Task Coach_RecordsGame_ListsIt_AndDeletesIt()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var (team, roster) = await DemoTeamAsync(coach);

        var response = await coach.PostAsJsonAsync($"/api/v1/teams/{team.Id}/games", new
        {
            playedOn = Today,
            opponent = "  Test Opponent  ",
            lines = new[] { Line(roster[0].PlayerId), Line(roster[1].PlayerId, fgm: 2, fga: 5, tpm: 0, tpa: 0, ftm: 0, fta: 0) },
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var game = (await response.Content.ReadFromJsonAsync<GameBody>())!;
        Assert.Equal("Test Opponent", game.Opponent);
        Assert.Equal(11 + 4, game.TeamScore); // no final score given: the sum of the players' points

        var games = await coach.GetFromJsonAsync<List<GameBody>>($"/api/v1/teams/{team.Id}/games");
        Assert.Contains(games!, g => g.Id == game.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await coach.DeleteAsync($"/api/v1/teams/{team.Id}/games/{game.Id}")).StatusCode);
        games = await coach.GetFromJsonAsync<List<GameBody>>($"/api/v1/teams/{team.Id}/games");
        Assert.DoesNotContain(games!, g => g.Id == game.Id);
    }

    [Fact]
    public async Task RecordGame_RejectsInconsistentOrForeignLines()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var (team, roster) = await DemoTeamAsync(coach);
        var url = $"/api/v1/teams/{team.Id}/games";

        // Points must add up when shots are recorded.
        var mismatch = await coach.PostAsJsonAsync(url, new { playedOn = Today, lines = new[] { Line(roster[0].PlayerId, points: 30) } });
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);

        // Made can't exceed attempted.
        var overMade = await coach.PostAsJsonAsync(url, new { playedOn = Today, lines = new[] { Line(roster[0].PlayerId, fgm: 6, fga: 5) } });
        Assert.Equal(HttpStatusCode.BadRequest, overMade.StatusCode);

        // A player who isn't on the roster.
        var stranger = await coach.PostAsJsonAsync(url, new { playedOn = Today, lines = new[] { Line(Guid.NewGuid()) } });
        Assert.Equal(HttpStatusCode.BadRequest, stranger.StatusCode);

        // Games happen in the past.
        var future = DateTime.UtcNow.AddDays(3).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var inFuture = await coach.PostAsJsonAsync(url, new { playedOn = future, lines = new[] { Line(roster[0].PlayerId) } });
        Assert.Equal(HttpStatusCode.BadRequest, inFuture.StatusCode);

        // The same player twice.
        var twice = await coach.PostAsJsonAsync(url, new { playedOn = Today, lines = new[] { Line(roster[0].PlayerId), Line(roster[0].PlayerId) } });
        Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);
    }

    [Fact]
    public async Task OtherCoach_CannotRecord_AndPlayerCannotRecord()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var (team, roster) = await DemoTeamAsync(coach);
        var body = new { playedOn = Today, lines = new[] { Line(roster[0].PlayerId) } };

        var other = await factory.NewCoachAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"/api/v1/teams/{team.Id}/games", body)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/teams/{team.Id}/games")).StatusCode);

        var player = await factory.LoginAsAsync("Player");
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsJsonAsync($"/api/v1/teams/{team.Id}/games", body)).StatusCode);
        // ...but a rostered player may read the team's games.
        Assert.Equal(HttpStatusCode.OK, (await player.GetAsync($"/api/v1/teams/{team.Id}/games")).StatusCode);
    }

    [Fact]
    public async Task Twins_ShowSeededPlayersWithNbaMatches_AndPlayerSeesOnlyOwnTeams()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var twins = (await coach.GetFromJsonAsync<TwinsBody>("/api/v1/stats/twins"))!;
        Assert.True(twins.NbaAvailable);
        Assert.Equal("2026-27", twins.NbaSeason);

        // The demo seeder records four games per demo team.
        var omer = twins.Players.Single(p => p.FullName == "עומר השחקן (דמו)");
        Assert.True(omer.Averages.Games >= 4);
        Assert.NotNull(omer.Averages.FieldGoalPct);
        Assert.Equal(3, omer.Matches.Count);
        Assert.True(omer.Matches[0].Similarity >= omer.Matches[1].Similarity);
        Assert.All(omer.Matches, m => Assert.InRange(m.Similarity, 0, 100));

        var team = twins.Teams.Single(t => t.Name == "הפועל נוער (דמו)");
        Assert.True(team.Averages.Games >= 4);
        Assert.NotEmpty(team.Matches);

        var player = await factory.LoginAsAsync("Player");
        var own = (await player.GetFromJsonAsync<TwinsBody>("/api/v1/stats/twins"))!;
        Assert.All(own.Teams, t => Assert.Equal("הפועל נוער (דמו)", t.Name));
        Assert.DoesNotContain(own.Players, p => p.FullName == "רון אברהם (דמו)");
    }

    [Fact]
    public async Task NbaEndpoints_ScoreboardNeedsLogin_ImagesAreAnonymous()
    {
        var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/nba/scoreboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/stats/twins")).StatusCode);

        var image = await anonymous.GetAsync("/api/v1/nba/images/players/1001");
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/png", image.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/v1/nba/images/players/9999")).StatusCode);

        var coach = await factory.LoginAsAsync("Coach");
        var board = (await coach.GetFromJsonAsync<ScoreboardBody>("/api/v1/nba/scoreboard"))!;
        Assert.True(board.Available);
        Assert.Single(board.Games);
    }
}
