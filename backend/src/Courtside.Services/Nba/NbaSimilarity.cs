namespace Courtside.Services.Nba;

/// <summary>
/// Finds the NBA players (or teams) whose statistical profile is closest to a local one.
///
/// Why this design:
/// - Players are compared per 36 minutes, so a sixth man and a starter with the same rate of production look alike;
///   raw per-game numbers would mostly measure playing time.
/// - Teams are compared on pace-free ratios (shooting splits, shot mix, and assists/rebounds/steals/blocks/turnovers per point),
///   because a 32-minute youth game scores far fewer points than a 48-minute NBA game.
/// - Every feature is turned into a z-score against the NBA distribution, so "2 more assists" and "5% better from three"
///   weigh by how unusual they are in the league, not by their units. Local z-scores are clamped, because amateur
///   numbers can sit far outside the NBA range and one outlier should not decide the match alone.
/// - Distance is a weighted root-mean-square of z differences over the features both sides have (a player who never
///   shot a three has no 3P%), and similarity is 100·exp(-d²/2): identical profiles score 100, one standard deviation apart about 61.
/// </summary>
public static class NbaSimilarity
{
    private const double ZClamp = 3.5;
    private const int MinSharedFeatures = 5;

    private static readonly (string Name, double Weight, Func<StatProfile, double?> Get)[] PlayerFeatures =
    [
        ("pts36", 1.2, p => Per36(p, p.Points)),
        ("reb36", 1.0, p => Per36(p, p.Rebounds)),
        ("ast36", 1.0, p => Per36(p, p.Assists)),
        ("stl36", 0.6, p => Per36(p, p.Steals)),
        ("blk36", 0.6, p => Per36(p, p.Blocks)),
        ("tov36", 0.5, p => Per36(p, p.Turnovers)),
        ("fg", 0.7, p => p.FieldGoalPct),
        ("three", 0.6, p => p.ThreePointPct),
        ("ft", 0.4, p => p.FreeThrowPct),
        ("threeRate", 0.8, p => p.FieldGoalsAttempted > 0 ? p.ThreePointersAttempted / p.FieldGoalsAttempted : null),
    ];

    private static readonly (string Name, double Weight, Func<StatProfile, double?> Get)[] TeamFeatures =
    [
        ("fg", 1.0, p => p.FieldGoalPct),
        ("three", 1.0, p => p.ThreePointPct),
        ("ft", 0.6, p => p.FreeThrowPct),
        ("threeRate", 1.0, p => p.FieldGoalsAttempted > 0 ? p.ThreePointersAttempted / p.FieldGoalsAttempted : null),
        ("ftRate", 0.6, p => p.FieldGoalsAttempted > 0 ? p.FreeThrowsAttempted / p.FieldGoalsAttempted : null),
        ("astPerPt", 1.0, p => PerPoint(p, p.Assists)),
        ("rebPerPt", 1.0, p => PerPoint(p, p.Rebounds)),
        ("stlPerPt", 0.6, p => PerPoint(p, p.Steals)),
        ("blkPerPt", 0.6, p => PerPoint(p, p.Blocks)),
        ("tovPerPt", 0.8, p => PerPoint(p, p.Turnovers)),
    ];

    public static IReadOnlyList<(NbaPlayer Player, double Similarity)> MatchPlayers(StatProfile local, IReadOnlyList<NbaPlayer> league, int take) =>
        Match(local, league, n => n.Stats, PlayerFeatures, take);

    public static IReadOnlyList<(NbaTeam Team, double Similarity)> MatchTeams(StatProfile local, IReadOnlyList<NbaTeam> league, int take) =>
        Match(local, league, n => n.Stats, TeamFeatures, take);

    /// <summary>Similarity (0-100) from a weighted RMS distance in standard deviations.</summary>
    public static double ToSimilarity(double distance) => Math.Round(100 * Math.Exp(-distance * distance / 2), 1);

    private static List<(T Item, double Similarity)> Match<T>(
        StatProfile local,
        IReadOnlyList<T> league,
        Func<T, StatProfile> statsOf,
        (string Name, double Weight, Func<StatProfile, double?> Get)[] features,
        int take)
    {
        if (league.Count < 2 || local.Games == 0)
        {
            return [];
        }

        var scales = features.Select(f => Scale(league.Select(item => f.Get(statsOf(item))))).ToArray();
        var localZ = features.Select((f, i) => Z(f.Get(local), scales[i], clamp: true)).ToArray();

        var results = new List<(T Item, double Similarity)>(league.Count);
        foreach (var item in league)
        {
            var stats = statsOf(item);
            double sum = 0, weights = 0;
            var shared = 0;
            for (var i = 0; i < features.Length; i++)
            {
                if (localZ[i] is not { } a || Z(features[i].Get(stats), scales[i], clamp: false) is not { } b)
                {
                    continue;
                }
                sum += features[i].Weight * (a - b) * (a - b);
                weights += features[i].Weight;
                shared++;
            }
            if (shared >= Math.Min(MinSharedFeatures, features.Length))
            {
                results.Add((item, ToSimilarity(Math.Sqrt(sum / weights))));
            }
        }
        return [.. results.OrderByDescending(r => r.Similarity).Take(take)];
    }

    private static double? Per36(StatProfile p, double perGame) => p.Minutes > 0 ? perGame / p.Minutes * 36 : null;

    private static double? PerPoint(StatProfile p, double perGame) => p.Points > 0 ? perGame / p.Points : null;

    private static (double Mean, double Std)? Scale(IEnumerable<double?> values)
    {
        var list = values.Where(v => v is not null && double.IsFinite(v.Value)).Select(v => v!.Value).ToList();
        if (list.Count < 2)
        {
            return null;
        }
        var mean = list.Average();
        var std = Math.Sqrt(list.Sum(v => (v - mean) * (v - mean)) / (list.Count - 1));
        return std > 1e-9 ? (mean, std) : null;
    }

    private static double? Z(double? value, (double Mean, double Std)? scale, bool clamp)
    {
        if (value is not { } v || !double.IsFinite(v) || scale is not { } s)
        {
            return null;
        }
        var z = (v - s.Mean) / s.Std;
        return clamp ? Math.Clamp(z, -ZClamp, ZClamp) : z;
    }
}
