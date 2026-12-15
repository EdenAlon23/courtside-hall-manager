using System.Globalization;
using System.Text.Json;

using Courtside.Core.Abstractions;

namespace Courtside.Services.Ai;

/// <summary>
/// The Hebrew evaluation set for the booking assistant (spec 05, S4: at least 80% of sentences fully correct).
/// Shared by the unit test (rule-based provider, every CI run) and the live Claude run (tools/Courtside.AiEval).
/// </summary>
public sealed class BookingEvalSet
{
    public static readonly AiChoice[] Courts =
    [
        new(Guid.Parse("00000000-0000-0000-0000-000000000001"), "מגרש 1"),
        new(Guid.Parse("00000000-0000-0000-0000-000000000002"), "מגרש 2"),
        new(Guid.Parse("00000000-0000-0000-0000-000000000003"), "מגרש 3"),
    ];

    public static readonly AiChoice[] Teams =
    [
        new(Guid.Parse("00000000-0000-0000-0000-0000000000a1"), "הפועל נוער (דמו)"),
        new(Guid.Parse("00000000-0000-0000-0000-0000000000b2"), "מכבי בוגרים (דמו)"),
    ];

    public required DateOnly Today { get; init; }
    public required IReadOnlyList<BookingEvalCase> Cases { get; init; }

    public BookingIntentContext Context => new(Today, Today.DayOfWeek, new TimeOnly(7, 0), new TimeOnly(23, 0), 30, Courts, Teams);

    public static BookingEvalSet Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        return new BookingEvalSet
        {
            Today = DateOnly.Parse(root.GetProperty("today").GetString()!, CultureInfo.InvariantCulture),
            Cases = [.. root.GetProperty("cases").EnumerateArray().Select(c => new BookingEvalCase(
                c.GetProperty("text").GetString()!,
                c.GetProperty("court").ValueKind == JsonValueKind.Null ? null : c.GetProperty("court").GetInt32(),
                c.GetProperty("team").GetString(),
                c.GetProperty("date").GetString() is { } d ? DateOnly.Parse(d, CultureInfo.InvariantCulture) : null,
                c.GetProperty("start").GetString() is { } s ? TimeOnly.Parse(s, CultureInfo.InvariantCulture) : null,
                c.GetProperty("duration").ValueKind == JsonValueKind.Null ? null : c.GetProperty("duration").GetInt32()))],
        };
    }

    /// <summary>Returns the list of fields that differ from the expectation (empty = fully correct).</summary>
    public static IReadOnlyList<string> Compare(BookingEvalCase expected, BookingIntent actual)
    {
        var diffs = new List<string>();
        var expectedCourt = expected.Court is { } n ? Courts[n - 1].Id : (Guid?)null;
        var expectedTeam = expected.Team is { } t ? Teams.First(x => x.Name.Contains(t, StringComparison.Ordinal)).Id : (Guid?)null;
        if (actual.CourtId != expectedCourt) diffs.Add($"court {Name(actual.CourtId, Courts)} != {Name(expectedCourt, Courts)}");
        if (actual.TeamId != expectedTeam) diffs.Add($"team {Name(actual.TeamId, Teams)} != {Name(expectedTeam, Teams)}");
        if (actual.Date != expected.Date) diffs.Add($"date {actual.Date} != {expected.Date}");
        if (actual.StartTime != expected.Start) diffs.Add($"start {actual.StartTime} != {expected.Start}");
        if (actual.DurationMinutes != expected.Duration) diffs.Add($"duration {actual.DurationMinutes} != {expected.Duration}");
        return diffs;
    }

    private static string Name(Guid? id, AiChoice[] choices) => id is null ? "null" : choices.FirstOrDefault(c => c.Id == id)?.Name ?? id.ToString()!;
}

public sealed record BookingEvalCase(string Text, int? Court, string? Team, DateOnly? Date, TimeOnly? Start, int? Duration);
