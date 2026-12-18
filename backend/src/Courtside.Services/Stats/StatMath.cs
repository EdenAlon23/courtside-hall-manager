using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Services.Nba;

namespace Courtside.Services.Stats;

/// <summary>Turns box score lines into per-game profiles. Percentages come from totals (made/attempted), not from averaging game percentages.</summary>
internal static class StatMath
{
    public static StatProfile PlayerProfile(IEnumerable<PlayerGameStat> lines)
    {
        var list = lines.ToList();
        return FromTotals(list.Count, [.. list.Select(ToInput)]);
    }

    /// <summary>A team's per-game totals: each game's lines are summed, then averaged over games. Minutes are per player-game sum, so they stay out of team matching.</summary>
    public static StatProfile TeamProfile(IEnumerable<PlayerGameStat> lines)
    {
        var list = lines.ToList();
        var gameCount = list.Select(l => l.GameId).Distinct().Count();
        return FromTotals(gameCount, [.. list.Select(ToInput)]);
    }

    public static StatLineInput ToInput(PlayerGameStat l) =>
        new(l.PlayerId, l.Minutes, l.Points, l.Rebounds, l.Assists, l.Steals, l.Blocks, l.Turnovers,
            l.FieldGoalsMade, l.FieldGoalsAttempted, l.ThreePointersMade, l.ThreePointersAttempted, l.FreeThrowsMade, l.FreeThrowsAttempted);

    public static StatAveragesDto ToAverages(StatProfile p) =>
        new(p.Games, R(p.Minutes), R(p.Points), R(p.Rebounds), R(p.Assists), R(p.Steals), R(p.Blocks), R(p.Turnovers),
            p.FieldGoalPct is { } fg ? R(fg) : null,
            p.ThreePointPct is { } three ? R(three) : null,
            p.FreeThrowPct is { } ft ? R(ft) : null);

    private static StatProfile FromTotals(int games, IReadOnlyList<StatLineInput> lines)
    {
        if (games == 0)
        {
            return new StatProfile(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, null, null);
        }
        double Sum(Func<StatLineInput, short> f) => lines.Sum(l => (double)f(l));
        double Avg(Func<StatLineInput, short> f) => Sum(f) / games;
        double? Pct(Func<StatLineInput, short> made, Func<StatLineInput, short> attempted) =>
            Sum(attempted) > 0 ? 100 * Sum(made) / Sum(attempted) : null;

        return new StatProfile(
            games,
            Avg(l => l.Minutes),
            Avg(l => l.Points),
            Avg(l => l.Rebounds),
            Avg(l => l.Assists),
            Avg(l => l.Steals),
            Avg(l => l.Blocks),
            Avg(l => l.Turnovers),
            Avg(l => l.FieldGoalsAttempted),
            Avg(l => l.ThreePointersAttempted),
            Avg(l => l.FreeThrowsAttempted),
            Pct(l => l.FieldGoalsMade, l => l.FieldGoalsAttempted),
            Pct(l => l.ThreePointersMade, l => l.ThreePointersAttempted),
            Pct(l => l.FreeThrowsMade, l => l.FreeThrowsAttempted));
    }

    private static double R(double v) => Math.Round(v, 1);
}
