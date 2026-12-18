using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

using Courtside.Core.Abstractions;
using Courtside.Core.Dtos;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Courtside.Services.Nba;

public interface INbaDataService
{
    /// <summary>League-wide season averages (players and teams). Null when ESPN cannot be reached and nothing is cached.</summary>
    Task<NbaSnapshot?> GetSnapshotAsync(CancellationToken ct);

    /// <summary>Today's scoreboard (live scores during games). Never throws on upstream failure.</summary>
    Task<NbaScoreboardDto> GetScoreboardAsync(CancellationToken ct);

    /// <summary>A player headshot or team logo, fetched server-side so the site's strict CSP/COEP need no third-party origin.</summary>
    Task<NbaImage?> GetImageAsync(NbaImageKind kind, string key, CancellationToken ct);
}

public enum NbaImageKind
{
    Player,
    Team,
}

public sealed record NbaImage(byte[] Content, string ContentType);

/// <summary>
/// Reads ESPN's public, keyless JSON endpoints. They are undocumented, so parsing is defensive (stats are looked up by name)
/// and every failure degrades to "NBA data unavailable" instead of an error page.
/// Caching keeps us polite and fast: league stats for 6 hours (they change once a night), the scoreboard for 30 seconds,
/// images for a day. One refresh runs at a time, so a burst of visitors after a cold start makes one set of upstream calls.
/// </summary>
internal sealed partial class EspnNbaDataService(
    IHttpClientFactory httpFactory,
    IMemoryCache cache,
    IClock clock,
    ILogger<EspnNbaDataService> logger) : INbaDataService
{
    public const string HttpClientName = "espn";
    private const string SnapshotKey = "nba:snapshot";
    private const string ScoreboardKey = "nba:scoreboard";
    private const int MaxImageBytes = 512 * 1024;
    private static readonly TimeSpan SnapshotTtl = TimeSpan.FromHours(6);
    private static readonly SemaphoreSlim RefreshGate = new(1, 1);

    private const string StatsBase = "https://site.web.api.espn.com/apis/common/v3/sports/basketball/nba/statistics/byathlete";
    private const string SiteBase = "https://site.api.espn.com/apis/site/v2/sports/basketball/nba";

    public async Task<NbaSnapshot?> GetSnapshotAsync(CancellationToken ct)
    {
        if (cache.TryGetValue(SnapshotKey, out NbaSnapshot? cached))
        {
            return cached;
        }

        await RefreshGate.WaitAsync(ct);
        try
        {
            if (cache.TryGetValue(SnapshotKey, out cached))
            {
                return cached;
            }
            var snapshot = await LoadSnapshotAsync(ct);
            // A failed refresh is remembered briefly, so ESPN being down doesn't make every page load wait for timeouts.
            cache.Set(SnapshotKey, snapshot, snapshot is null ? TimeSpan.FromMinutes(5) : SnapshotTtl);
            return snapshot;
        }
        finally
        {
            RefreshGate.Release();
        }
    }

    public async Task<NbaScoreboardDto> GetScoreboardAsync(CancellationToken ct)
    {
        if (cache.TryGetValue(ScoreboardKey, out NbaScoreboardDto? cached) && cached is not null)
        {
            return cached;
        }

        NbaScoreboardDto result;
        try
        {
            using var doc = await GetJsonAsync($"{SiteBase}/scoreboard", ct);
            result = new NbaScoreboardDto(ParseScoreboard(doc.RootElement), true, clock.UtcNow);
        }
        catch (Exception ex) when (IsUpstreamFailure(ex, ct))
        {
            LogUpstreamFailed(logger, ex, "scoreboard");
            result = new NbaScoreboardDto([], false, clock.UtcNow);
        }
        cache.Set(ScoreboardKey, result, TimeSpan.FromSeconds(30));
        return result;
    }

    public async Task<NbaImage?> GetImageAsync(NbaImageKind kind, string key, CancellationToken ct)
    {
        // Only ids ESPN itself uses are accepted, and the host is fixed: the endpoint can't be used to fetch arbitrary URLs.
        var url = kind switch
        {
            NbaImageKind.Player when PlayerIdPattern().IsMatch(key) => $"https://a.espncdn.com/i/headshots/nba/players/full/{key}.png",
            NbaImageKind.Team when TeamAbbreviationPattern().IsMatch(key) =>
                $"https://a.espncdn.com/i/teamlogos/nba/500/{key.ToLowerInvariant()}.png",
            _ => null,
        };
        if (url is null)
        {
            return null;
        }

        var cacheKey = $"nba:img:{url}";
        if (cache.TryGetValue(cacheKey, out NbaImage? cached))
        {
            return cached;
        }

        NbaImage? image = null;
        try
        {
            using var response = await httpFactory.CreateClient(HttpClientName).GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            var type = response.Content.Headers.ContentType?.MediaType;
            if (response.IsSuccessStatusCode && type is "image/png" or "image/jpeg" or "image/webp" &&
                response.Content.Headers.ContentLength is null or <= MaxImageBytes)
            {
                var bytes = await response.Content.ReadAsByteArrayAsync(ct);
                if (bytes.Length <= MaxImageBytes)
                {
                    image = new NbaImage(bytes, type!);
                }
            }
        }
        catch (Exception ex) when (IsUpstreamFailure(ex, ct))
        {
            LogUpstreamFailed(logger, ex, "image");
        }
        cache.Set(cacheKey, image, image is null ? TimeSpan.FromMinutes(30) : TimeSpan.FromDays(1));
        return image;
    }

    private async Task<NbaSnapshot?> LoadSnapshotAsync(CancellationToken ct)
    {
        try
        {
            var playersTask = LoadPlayersAsync(ct);
            var teamsTask = LoadTeamsAsync(ct);
            var (season, players) = await playersTask;
            var teams = await teamsTask;
            if (players.Count < 20)
            {
                return null;
            }
            return new NbaSnapshot(season, clock.UtcNow, players, teams);
        }
        catch (Exception ex) when (IsUpstreamFailure(ex, ct))
        {
            LogUpstreamFailed(logger, ex, "season stats");
            return null;
        }
    }

    private async Task<(string Season, List<NbaPlayer> Players)> LoadPlayersAsync(CancellationToken ct)
    {
        var players = new List<NbaPlayer>();
        var season = "";
        for (var page = 1; page <= 10; page++)
        {
            // Qualified players only (enough games/minutes), sorted by scoring; ESPN's current season is the default.
            var url = string.Create(CultureInfo.InvariantCulture,
                $"{StatsBase}?region=us&lang=en&contentorigin=espn&isqualified=true&page={page}&limit=100&sort=offensive.avgPoints%3Adesc");
            using var doc = await GetJsonAsync(url, ct);
            var root = doc.RootElement;
            if (season.Length == 0 && root.TryGetProperty("requestedSeason", out var requested))
            {
                season = Str(requested, "displayName") ?? "";
            }
            players.AddRange(ParseAthletes(root));

            var pages = root.TryGetProperty("pagination", out var pagination) && pagination.TryGetProperty("pages", out var p) &&
                        p.ValueKind == JsonValueKind.Number ? p.GetInt32() : 1;
            if (page >= pages)
            {
                break;
            }
        }
        return (season, players);
    }

    private async Task<List<NbaTeam>> LoadTeamsAsync(CancellationToken ct)
    {
        using var list = await GetJsonAsync($"{SiteBase}/teams", ct);
        var refs = new List<(string Id, string Abbr, string Name, string? Color)>();
        foreach (var sport in Arr(list.RootElement, "sports"))
        {
            foreach (var league in Arr(sport, "leagues"))
            {
                foreach (var wrapper in Arr(league, "teams"))
                {
                    if (wrapper.TryGetProperty("team", out var team) && Str(team, "id") is { } id && Str(team, "abbreviation") is { } abbr)
                    {
                        refs.Add((id, abbr, Str(team, "displayName") ?? abbr, Str(team, "color")));
                    }
                }
            }
        }

        // 30 small calls, six at a time, once per 6 hours.
        using var throttle = new SemaphoreSlim(6);
        var tasks = refs.Select(async r =>
        {
            await throttle.WaitAsync(ct);
            try
            {
                using var doc = await GetJsonAsync($"{SiteBase}/teams/{Uri.EscapeDataString(r.Id)}/statistics", ct);
                return ParseTeamStats(doc.RootElement, r.Id, r.Abbr, r.Name, r.Color);
            }
            catch (Exception ex) when (IsUpstreamFailure(ex, ct))
            {
                LogUpstreamFailed(logger, ex, $"team {r.Abbr}");
                return null;
            }
            finally
            {
                throttle.Release();
            }
        });
        return [.. (await Task.WhenAll(tasks)).OfType<NbaTeam>()];
    }

    private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct)
    {
        using var response = await httpFactory.CreateClient(HttpClientName).GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
    }

    // ---- Parsing (internal for unit tests with recorded payloads) ----

    // Positions used when a payload has no "names" arrays (ESPN's documented order at the time of writing).
    private static readonly Dictionary<string, string[]> FallbackNames = new(StringComparer.Ordinal)
    {
        ["general"] = ["gamesPlayed", "avgMinutes", "avgFouls", "flagrantFouls", "technicalFouls", "ejections", "doubleDouble",
            "tripleDouble", "minutes", "rebounds", "fouls", "avgRebounds"],
        ["offensive"] = ["avgPoints", "avgFieldGoalsMade", "avgFieldGoalsAttempted", "fieldGoalPct", "avgThreePointFieldGoalsMade",
            "avgThreePointFieldGoalsAttempted", "threePointFieldGoalPct", "avgFreeThrowsMade", "avgFreeThrowsAttempted", "freeThrowPct",
            "avgAssists", "avgTurnovers"],
        ["defensive"] = ["avgSteals", "avgBlocks"],
    };

    internal static IEnumerable<NbaPlayer> ParseAthletes(JsonElement root)
    {
        var names = new Dictionary<string, string[]>(FallbackNames, StringComparer.Ordinal);
        foreach (var category in Arr(root, "categories"))
        {
            if (Str(category, "name") is { } name && category.TryGetProperty("names", out var n) && n.ValueKind == JsonValueKind.Array)
            {
                names[name] = [.. n.EnumerateArray().Select(e => e.GetString() ?? "")];
            }
        }

        foreach (var entry in Arr(root, "athletes"))
        {
            if (!entry.TryGetProperty("athlete", out var athlete) ||
                !long.TryParse(Str(athlete, "id"), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ||
                Str(athlete, "displayName") is not { } displayName)
            {
                continue;
            }

            var values = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var category in Arr(entry, "categories"))
            {
                if (Str(category, "name") is not { } catName || !names.TryGetValue(catName, out var keys))
                {
                    continue;
                }
                var i = 0;
                foreach (var v in Arr(category, "values"))
                {
                    if (i < keys.Length && v.ValueKind == JsonValueKind.Number && !values.ContainsKey(keys[i]))
                    {
                        values[keys[i]] = v.GetDouble();
                    }
                    i++;
                }
            }

            var stats = ToProfile(values);
            if (stats is null)
            {
                continue;
            }
            var position = athlete.TryGetProperty("position", out var pos)
                ? pos.ValueKind == JsonValueKind.Object ? Str(pos, "abbreviation") : pos.GetString()
                : null;
            yield return new NbaPlayer(id, displayName, Str(athlete, "teamShortName") ?? "", Str(athlete, "teamName") ?? "", position, stats);
        }
    }

    internal static NbaTeam? ParseTeamStats(JsonElement root, string id, string abbr, string name, string? color)
    {
        var values = new Dictionary<string, double>(StringComparer.Ordinal);
        if (root.TryGetProperty("results", out var results) && results.TryGetProperty("stats", out var stats))
        {
            foreach (var category in Arr(stats, "categories"))
            {
                foreach (var stat in Arr(category, "stats"))
                {
                    if (Str(stat, "name") is { } key && stat.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number)
                    {
                        values.TryAdd(key, v.GetDouble());
                    }
                }
            }
        }
        var profile = ToProfile(values);
        var record = root.TryGetProperty("team", out var team) ? Str(team, "recordSummary") : null;
        return profile is null ? null : new NbaTeam(id, abbr, name, color is null ? null : "#" + color.TrimStart('#'), record, profile);
    }

    internal static IReadOnlyList<NbaGameDto> ParseScoreboard(JsonElement root)
    {
        var games = new List<NbaGameDto>();
        foreach (var e in Arr(root, "events"))
        {
            if (Str(e, "id") is not { } id || !DateTimeOffset.TryParse(Str(e, "date"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var start))
            {
                continue;
            }
            var status = e.TryGetProperty("status", out var s) && s.TryGetProperty("type", out var t) ? t : default;
            var state = status.ValueKind == JsonValueKind.Object ? Str(status, "state") ?? "pre" : "pre";
            var detail = status.ValueKind == JsonValueKind.Object ? Str(status, "shortDetail") ?? "" : "";

            NbaScoreTeamDto? home = null, away = null;
            foreach (var competition in Arr(e, "competitions").Take(1))
            {
                foreach (var c in Arr(competition, "competitors"))
                {
                    if (!c.TryGetProperty("team", out var team) || Str(team, "abbreviation") is not { } abbr)
                    {
                        continue;
                    }
                    int? score = state == "pre" ? null
                        : int.TryParse(Str(c, "score"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var sc) ? sc : null;
                    var winner = c.TryGetProperty("winner", out var w) && w.ValueKind == JsonValueKind.True;
                    var color = Str(team, "color");
                    var dto = new NbaScoreTeamDto(abbr, Str(team, "shortDisplayName") ?? Str(team, "displayName") ?? abbr,
                        color is null ? null : "#" + color.TrimStart('#'), score, winner);
                    if (Str(c, "homeAway") == "home")
                    {
                        home = dto;
                    }
                    else
                    {
                        away = dto;
                    }
                }
            }
            if (home is not null && away is not null)
            {
                games.Add(new NbaGameDto(id, start, state, detail, home, away));
            }
        }
        return games;
    }

    private static StatProfile? ToProfile(Dictionary<string, double> v)
    {
        if (!v.TryGetValue("avgPoints", out var points))
        {
            return null;
        }
        double Get(string key) => v.TryGetValue(key, out var x) && double.IsFinite(x) ? x : 0;
        double? Pct(string key, string attemptsKey) =>
            v.TryGetValue(key, out var x) && double.IsFinite(x) && Get(attemptsKey) > 0 ? x : null;

        var threePct = v.ContainsKey("threePointFieldGoalPct") ? "threePointFieldGoalPct" : "threePointPct";
        var rebounds = v.TryGetValue("avgRebounds", out var r) ? r : Get("avgOffensiveRebounds") + Get("avgDefensiveRebounds");
        return new StatProfile(
            (int)Get("gamesPlayed"),
            Get("avgMinutes") > 0 ? Get("avgMinutes") : 48,
            points,
            rebounds,
            Get("avgAssists"),
            Get("avgSteals"),
            Get("avgBlocks"),
            Get("avgTurnovers"),
            Get("avgFieldGoalsAttempted"),
            Get("avgThreePointFieldGoalsAttempted"),
            Get("avgFreeThrowsAttempted"),
            Pct("fieldGoalPct", "avgFieldGoalsAttempted"),
            Pct(threePct, "avgThreePointFieldGoalsAttempted"),
            Pct("freeThrowPct", "avgFreeThrowsAttempted"));
    }

    private static JsonElement[] Arr(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array
            ? [.. a.EnumerateArray()]
            : [];

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v)
            ? v.ValueKind switch
            {
                JsonValueKind.String => v.GetString(),
                JsonValueKind.Number => v.GetRawText(),
                _ => null,
            }
            : null;

    private static bool IsUpstreamFailure(Exception ex, CancellationToken ct) =>
        !ct.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException;

    [GeneratedRegex("^[0-9]{1,10}$")]
    private static partial Regex PlayerIdPattern();

    [GeneratedRegex("^[A-Za-z]{2,4}$")]
    private static partial Regex TeamAbbreviationPattern();

    [LoggerMessage(Level = LogLevel.Warning, Message = "ESPN {What} unavailable")]
    private static partial void LogUpstreamFailed(ILogger logger, Exception exception, string what);
}
