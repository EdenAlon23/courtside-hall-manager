using System.Globalization;
using System.Text.RegularExpressions;

using Courtside.Core.Abstractions;
using Courtside.Core.Enums;
using Courtside.Services.Validation;

namespace Courtside.Services.Ai;

/// <summary>
/// A deterministic stand-in for Claude, used when no API key is configured (public demo, CI, tests).
/// It understands the common Hebrew phrasings in the evaluation set ("מחר ב-20:00 לשעתיים במגרש 1"),
/// so the feature is usable end to end without a key; Claude handles free-form text far better.
/// </summary>
internal sealed partial class RuleBasedAiAssistant : IAiAssistant
{
    public string ProviderName => "rules";

    private static readonly Dictionary<string, int> HourWords = new(StringComparer.Ordinal)
    {
        ["אחת"] = 1,
        ["שתיים"] = 2,
        ["שתים"] = 2,
        ["שלוש"] = 3,
        ["ארבע"] = 4,
        ["חמש"] = 5,
        ["שש"] = 6,
        ["שבע"] = 7,
        ["שמונה"] = 8,
        ["תשע"] = 9,
        ["עשר"] = 10,
        ["אחת עשרה"] = 11,
        ["אחת-עשרה"] = 11,
        ["שתים עשרה"] = 12,
        ["שתים-עשרה"] = 12,
    };

    private static readonly (string Word, DayOfWeek Day)[] DayWords =
    [
        ("ראשון", DayOfWeek.Sunday), ("שני", DayOfWeek.Monday), ("שלישי", DayOfWeek.Tuesday), ("רביעי", DayOfWeek.Wednesday),
        ("חמישי", DayOfWeek.Thursday), ("שישי", DayOfWeek.Friday), ("שבת", DayOfWeek.Saturday),
    ];

    private static readonly (string Letter, DayOfWeek Day)[] DayLetters =
    [
        ("א", DayOfWeek.Sunday), ("ב", DayOfWeek.Monday), ("ג", DayOfWeek.Tuesday), ("ד", DayOfWeek.Wednesday),
        ("ה", DayOfWeek.Thursday), ("ו", DayOfWeek.Friday),
    ];

    public Task<AiResult<BookingIntent>> ExtractBookingAsync(BookingIntentContext context, string text, CancellationToken ct)
    {
        var normalized = Normalize(text);
        var date = ParseDate(normalized, context.TodayLocal);
        var (start, end) = ParseTimes(normalized);
        var duration = ParseDuration(normalized) ?? (start is { } s && end is { } e && e > s ? (int)(e - s).TotalMinutes : null);
        var court = MatchCourt(normalized, context.Courts);
        var team = MatchTeam(normalized, context.Teams);

        var found = new[] { court is not null, date is not null, start is not null, duration is not null }.Count(f => f);
        string? question = court is null && context.Courts.Count > 1
            ? (ServerText.IsHebrew ? "באיזה מגרש?" : "Which court?") + $" ({string.Join(", ", context.Courts.Select(c => c.Name))})"
            : null;
        if (court is null && context.Courts.Count == 1)
        {
            court = context.Courts[0].Id;
            found++;
        }

        var intent = new BookingIntent(court, team, date, start, duration, found / 4.0, question, HalfCourt: text.Contains("חצי מגרש", StringComparison.Ordinal));
        return Task.FromResult(new AiResult<BookingIntent>(intent, 0, 0));
    }

    public Task<AiResult<MessageDraft>> DraftMessageAsync(MessageDraftContext context, CancellationToken ct)
    {
        var intent = context.Intent.Trim().TrimEnd('.', '!');
        var team = context.TeamName is null ? string.Empty : StripDemo(context.TeamName);
        if (!ServerText.IsHebrew)
        {
            return Task.FromResult(new AiResult<MessageDraft>(EnglishDraft(context.Tone, team, intent), 0, 0));
        }

        var draft = context.Tone == MessageTone.Formal
            ? new MessageDraft(
                "עדכון מהצוות המקצועי",
                $"שלום לשחקני {team}".TrimEnd() + $",\nלתשומת לבכם: {intent}.\nנא לאשר הגעה באפליקציה.\nתודה,\nהצוות המקצועי")
            : new MessageDraft(
                "עדכון לקבוצה",
                $"היי {team}".TrimEnd() + $"! 🏀\n{intent}.\nתעדכנו באפליקציה אם אתם מגיעים. נתראה על הפרקט! 💪");
        return Task.FromResult(new AiResult<MessageDraft>(draft, 0, 0));
    }

    private static string Normalize(string text) =>
        Whitespace().Replace(text.Replace('״', '"').Replace('׳', '\'').Replace('–', '-').Replace('־', '-'), " ").Trim();

    private static DateOnly? ParseDate(string text, DateOnly today)
    {
        if (text.Contains("מחרתיים", StringComparison.Ordinal)) return today.AddDays(2);
        if (text.Contains("מחר", StringComparison.Ordinal)) return today.AddDays(1);
        if (SaysToday(text)) return today;
        if (ParseNumericDate(text, today) is { } numericDate) return numericDate;

        var nextWeek = text.Contains("הבא", StringComparison.Ordinal) && text.Contains("שבוע", StringComparison.Ordinal)
            || EnglishNext().IsMatch(text);
        return ParseWeekday(text) is { } day ? NextDay(today, day, nextWeek) : null;
    }

    /// <summary>
    /// The weekday a sentence names ("ביום רביעי", "בשבת", "יום ד'") when nothing in it pins the date itself: no "היום",
    /// "today", "הערב" or date. Null otherwise. Claude reads English too, so both languages count. Shared with <see cref="AiService"/>, which applies it to every provider.
    /// </summary>
    internal static DayOfWeek? WeekdayWithoutExplicitDate(string text, DateOnly today)
    {
        var normalized = Normalize(text);
        return SaysToday(normalized) || ParseNumericDate(normalized, today) is not null || WrittenDate().IsMatch(normalized) ? null : ParseWeekday(normalized);
    }

    private static bool SaysToday(string text) =>
        text.Contains("היום", StringComparison.Ordinal) || text.Contains("הערב", StringComparison.Ordinal) || EnglishToday().IsMatch(text);

    private static DateOnly? ParseNumericDate(string text, DateOnly today)
    {
        var numeric = NumericDate().Match(text);
        if (numeric.Success)
        {
            var day = int.Parse(numeric.Groups["d"].Value, CultureInfo.InvariantCulture);
            var month = int.Parse(numeric.Groups["m"].Value, CultureInfo.InvariantCulture);
            var year = numeric.Groups["y"].Success ? int.Parse(numeric.Groups["y"].Value, CultureInfo.InvariantCulture) : today.Year;
            if (year < 100) year += 2000;
            if (month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month))
            {
                var candidate = new DateOnly(year, month, day);
                return !numeric.Groups["y"].Success && candidate < today ? candidate.AddYears(1) : candidate;
            }
        }
        return null;
    }

    private static DayOfWeek? ParseWeekday(string text)
    {
        foreach (var (word, day) in DayWords)
        {
            if (Regex.IsMatch(text, $@"(?:יום|ב)\s?-?{word}(?![א-ת])"))
            {
                return day;
            }
        }
        if (EnglishWeekday().Match(text) is { Success: true } english)
        {
            return Enum.Parse<DayOfWeek>(english.Value, ignoreCase: true);
        }
        var letter = DayLetter().Match(text);
        return letter.Success ? DayLetters.First(d => d.Letter == letter.Groups["l"].Value).Day : null;
    }

    /// <summary>Next occurrence of a weekday; "today" counts. "next week" pushes it at least seven days ahead.</summary>
    private static DateOnly NextDay(DateOnly today, DayOfWeek day, bool nextWeek)
    {
        var delta = ((int)day - (int)today.DayOfWeek + 7) % 7;
        if (nextWeek && delta < 7) delta += 7;
        return today.AddDays(delta);
    }

    private static (TimeOnly? Start, TimeOnly? End) ParseTimes(string text)
    {
        var isEvening = text.Contains("ערב", StringComparison.Ordinal) || text.Contains("אחה\"צ", StringComparison.Ordinal)
            || text.Contains("אחר הצהריים", StringComparison.Ordinal) || text.Contains("בלילה", StringComparison.Ordinal);

        var range = TimeRange().Match(text);
        if (range.Success)
        {
            return (ToTime(range.Groups["h1"].Value, range.Groups["m1"].Value, isEvening),
                    ToTime(range.Groups["h2"].Value, range.Groups["m2"].Value, isEvening));
        }

        TimeOnly? start = null;
        var digits = ClockTime().Match(text);
        if (!digits.Success)
        {
            digits = BareClock().Match(text);
        }
        if (digits.Success)
        {
            start = ToTime(digits.Groups["h"].Value, digits.Groups["m"].Value, isEvening);
        }
        else
        {
            start = HourWord(text, @"(?:בשעה\s|ב-?|ב\s|מ-?)", isEvening);
        }

        TimeOnly? end = null;
        var until = UntilTime().Match(text);
        if (until.Success)
        {
            end = ToTime(until.Groups["h"].Value, until.Groups["m"].Value, isEvening);
        }
        else
        {
            end = HourWord(text, @"עד\s?(?:השעה\s)?", isEvening);
        }
        return (start, end);
    }

    /// <summary>Hours written as words ("בשמונה בערב", "משש עד שמונה"), with an optional "וחצי".</summary>
    private static TimeOnly? HourWord(string text, string prefix, bool isEvening)
    {
        foreach (var (word, hour) in HourWords.OrderByDescending(w => w.Key.Length))
        {
            if (Regex.IsMatch(text, $@"{prefix}{word}(?![א-ת])"))
            {
                var half = Regex.IsMatch(text, $@"{prefix}{word}\s?וחצי");
                return ToTime(hour.ToString(CultureInfo.InvariantCulture), half ? "30" : string.Empty, isEvening || hour < 7);
            }
        }
        return null;
    }

    /// <summary>"8" with "evening" means 20:00; a bare hour before 7 is assumed to be p.m. (the hall opens at 07:00).</summary>
    private static TimeOnly? ToTime(string hourText, string minuteText, bool isEvening)
    {
        var hour = int.Parse(hourText, CultureInfo.InvariantCulture);
        var minute = string.IsNullOrEmpty(minuteText) ? 0 : int.Parse(minuteText, CultureInfo.InvariantCulture);
        if (hour is < 0 or > 23 || minute is < 0 or > 59) return null;
        if (hour < 12 && (isEvening || hour < 7)) hour += 12;
        return new TimeOnly(hour, minute);
    }

    private static int? ParseDuration(string text)
    {
        if (text.Contains("שעתיים וחצי", StringComparison.Ordinal)) return 150;
        if (text.Contains("שעתיים", StringComparison.Ordinal)) return 120;
        if (Regex.IsMatch(text, @"(?<!ב)שעה וחצי")) return 90;
        if (Regex.IsMatch(text, @"(?:^|ל|של\s|למשך\s)(?:שעה|שעה אחת)(?![א-ת])")) return 60;
        if (text.Contains("חצי שעה", StringComparison.Ordinal)) return 30;

        var minutes = MinutesDuration().Match(text);
        if (minutes.Success) return int.Parse(minutes.Groups["n"].Value, CultureInfo.InvariantCulture);

        var hours = HoursDuration().Match(text);
        if (hours.Success)
        {
            var value = double.Parse(hours.Groups["n"].Value, CultureInfo.InvariantCulture);
            return (int)Math.Round(value * 60);
        }
        foreach (var (word, n) in new[] { ("שלוש", 3), ("ארבע", 4), ("חמש", 5) })
        {
            if (Regex.IsMatch(text, $@"{word} שעות")) return n * 60;
        }
        return null;
    }

    private static Guid? MatchCourt(string text, IReadOnlyList<AiChoice> courts)
    {
        foreach (var court in courts.OrderByDescending(c => c.Name.Length))
        {
            if (text.Contains(StripDemo(court.Name), StringComparison.Ordinal)) return court.Id;
        }
        var number = CourtNumber().Match(text);
        if (number.Success)
        {
            var n = number.Groups["n"].Value;
            var byNumber = courts.FirstOrDefault(c => Regex.IsMatch(c.Name, $@"(?<!\d){n}(?!\d)"));
            if (byNumber is not null) return byNumber.Id;
        }
        if (Regex.IsMatch(text, "מגרש (?:ה)?ראשי") || text.Contains("מגרש מרכזי", StringComparison.Ordinal))
        {
            return courts.Count > 0 ? courts[0].Id : null;
        }
        return null;
    }

    private static Guid? MatchTeam(string text, IReadOnlyList<AiChoice> teams)
    {
        Guid? best = null;
        var bestScore = 0;
        foreach (var team in teams)
        {
            var words = StripDemo(team.Name).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length > 1);
            var score = words.Count(w => text.Contains(w, StringComparison.Ordinal));
            if (score > bestScore)
            {
                (best, bestScore) = (team.Id, score);
            }
        }
        return best;
    }

    private static MessageDraft EnglishDraft(MessageTone tone, string team, string intent) => tone == MessageTone.Formal
        ? new MessageDraft(
            "Update from the coaching staff",
            (team.Length == 0 ? "Dear players" : $"Dear {team} players") + $",\nPlease note: {intent}.\nPlease confirm your attendance in the app.\nThank you,\nThe coaching staff")
        : new MessageDraft(
            "Team update",
            $"Hey {team}".TrimEnd() + $"! 🏀\n{intent}.\nLet us know in the app if you're coming. See you on the court! 💪");

    private static string StripDemo(string name) => name.Replace("(דמו)", string.Empty, StringComparison.Ordinal).Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    // Not a length ("1.5 שעות", "1.5 hours"), but still a date before an hour ("30.12 שעה 20:00").
    [GeneratedRegex(@"(?<![\d:])(?<d>\d{1,2})[./](?<m>\d{1,2})(?:[./](?<y>\d{2,4}))?(?![\d:]|\s?שע(?:ות|ה(?!\s?\d))|[\s-]?(?:hours?|hrs?)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex NumericDate();

    /// <summary>Dates the rules cannot resolve but that still pin the day: 2026-12-30, "December 30", "the 30th", "30 בדצמבר".</summary>
    [GeneratedRegex(
        @"\b\d{4}-\d{1,2}-\d{1,2}\b|\b\d{1,2}(?:st|nd|rd|th)\b" +
        @"|\b\d{1,2}\s(?:of\s)?(?:jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)|\b(?:jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?\s\d{1,2}\b" +
        @"|\d{1,2}\s?[בל]?-?(?:ינואר|פברואר|מרץ|מרס|אפריל|מאי|יוני|יולי|אוגוסט|ספטמבר|אוקטובר|נובמבר|דצמבר)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WrittenDate();

    [GeneratedRegex(@"\b(?:sunday|monday|tuesday|wednesday|thursday|friday|saturday)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EnglishWeekday();

    [GeneratedRegex(@"\b(?:today|tonight|this\s(?:morning|afternoon|evening))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EnglishToday();

    [GeneratedRegex(@"\bnext\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EnglishNext();

    [GeneratedRegex(@"יום\s?(?<l>[א-ו])'")]
    private static partial Regex DayLetter();

    [GeneratedRegex(@"(?<h1>\d{1,2})(?::(?<m1>\d{2}))?\s?-\s?(?<h2>\d{1,2})(?::(?<m2>\d{2}))?(?!\s?(?:דק|שעות))")]
    private static partial Regex TimeRange();

    [GeneratedRegex(@"(?:בשעה\s?|ב\s?-?\s?|מ\s?-?\s?|ל\s?-?\s?)(?<h>\d{1,2})(?::(?<m>\d{2}))?(?!\s?(?:דק|שעות|שעה|[./]\d))(?![\d])")]
    private static partial Regex ClockTime();

    [GeneratedRegex(@"(?<![\d:])(?<h>\d{1,2}):(?<m>\d{2})(?![\d])")]
    private static partial Regex BareClock();

    [GeneratedRegex(@"עד\s?(?:השעה\s?)?-?(?<h>\d{1,2})(?::(?<m>\d{2}))?")]
    private static partial Regex UntilTime();

    [GeneratedRegex(@"(?<n>\d{2,3})\s?דק")]
    private static partial Regex MinutesDuration();

    [GeneratedRegex(@"(?<n>\d(?:\.\d)?)\s?שעות")]
    private static partial Regex HoursDuration();

    [GeneratedRegex(@"מגרש\s?(?:מס(?:פר|'|\.)?\s?)?(?<n>\d{1,2})")]
    private static partial Regex CourtNumber();
}
