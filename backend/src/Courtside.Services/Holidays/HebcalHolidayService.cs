using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

using Courtside.Core.Dtos;
using Courtside.Core.Exceptions;
using Courtside.Services.Time;
using Courtside.Services.Validation;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Courtside.Services.Holidays;

public interface IHolidayService
{
    /// <summary>Holidays between two dates (inclusive). Never throws on upstream failure: returns an empty list, since holidays are advisory.</summary>
    Task<IReadOnlyList<HolidayDto>> GetAsync(DateOnly fromDate, DateOnly toDate, CancellationToken ct);
}

/// <summary>
/// Reads the free Hebcal REST API (no key) for Israeli holidays in Hebrew and English. Results are cached per calendar month for 12 hours,
/// so a busy calendar makes at most one upstream call per month shown, and Hebcal being down only hides the holiday badges.
/// </summary>
internal sealed partial class HebcalHolidayService(HttpClient http, IMemoryCache cache, ILogger<HebcalHolidayService> logger) : IHolidayService
{
    public const int MaxRangeDays = 120;
    private static readonly TimeSpan CacheFor = TimeSpan.FromHours(12);

    public async Task<IReadOnlyList<HolidayDto>> GetAsync(DateOnly fromDate, DateOnly toDate, CancellationToken ct)
    {
        var (from, to) = (fromDate, toDate);
        SupportedDates.EnsureSupported("from", from);
        SupportedDates.EnsureSupported("to", to);
        if (to < from || to.DayNumber - from.DayNumber > MaxRangeDays)
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["to"] = [ServerText.Localize("The range must be 0-{0} days.", MaxRangeDays)] });
        }

        var result = new List<HolidayDto>();
        for (var month = new DateOnly(from.Year, from.Month, 1); month <= to; month = month.AddMonths(1))
        {
            var items = await GetMonthAsync(month, ct);
            // The API's request localization sets the UI culture from Accept-Language: Hebrew titles for "he", English otherwise.
            var hebrew = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "he";
            result.AddRange(items
                .Where(h => h.Date >= from && h.Date <= to)
                .Select(h => new HolidayDto(h.Date, hebrew ? h.HebrewTitle : h.EnglishTitle, h.Category, h.IsYomTov)));
        }
        return result;
    }

    private async Task<IReadOnlyList<CachedHoliday>> GetMonthAsync(DateOnly month, CancellationToken ct)
    {
        var key = $"hebcal:{month:yyyy-MM}";
        if (cache.TryGetValue(key, out IReadOnlyList<CachedHoliday>? cached) && cached is not null)
        {
            return cached;
        }

        var end = month.AddMonths(1).AddDays(-1);
        // i=on: Israel schedule (one-day yom tov). maj/min/mod: major, minor and modern (Yom HaAtzmaut etc.) holidays.
        var url = string.Create(CultureInfo.InvariantCulture, $"hebcal?v=1&cfg=json&lg=s&i=on&maj=on&min=on&mod=on&nx=off&ss=off&mf=off&c=off&s=off&geo=none&start={month:yyyy-MM-dd}&end={end:yyyy-MM-dd}");
        try
        {
            var response = await http.GetFromJsonAsync<HebcalResponse>(url, ct);
            var items = new List<CachedHoliday>();
            foreach (var item in response?.Items ?? [])
            {
                // Dates come as "2026-12-05" (or with a time for candle-lighting entries, which we don't request).
                if (item.Category is "holiday" && item.Date.Length >= 10 &&
                    DateOnly.TryParseExact(item.Date.AsSpan(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    items.Add(new CachedHoliday(date, item.Title, string.IsNullOrWhiteSpace(item.Hebrew) ? item.Title : item.Hebrew, item.Subcat ?? "holiday", item.Yomtov));
                }
            }
            cache.Set(key, (IReadOnlyList<CachedHoliday>)items, CacheFor);
            return items;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            if (ct.IsCancellationRequested)
            {
                throw;
            }
            LogHebcalUnavailable(logger, ex, month);
            // Short negative cache, so a Hebcal outage doesn't add a slow call to every calendar load.
            cache.Set(key, (IReadOnlyList<CachedHoliday>)[], TimeSpan.FromMinutes(10));
            return [];
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Hebcal unavailable for {Month}; showing no holidays")]
    private static partial void LogHebcalUnavailable(ILogger logger, Exception exception, DateOnly month);

    /// <summary>One holiday in both languages, so one cached Hebcal call serves Hebrew and English visitors.</summary>
    private sealed record CachedHoliday(DateOnly Date, string EnglishTitle, string HebrewTitle, string Category, bool IsYomTov);

    private sealed record HebcalResponse([property: JsonPropertyName("items")] List<HebcalItem>? Items);

    private sealed record HebcalItem(
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("date")] string Date,
        [property: JsonPropertyName("category")] string? Category,
        [property: JsonPropertyName("subcat")] string? Subcat,
        [property: JsonPropertyName("hebrew")] string? Hebrew,
        [property: JsonPropertyName("yomtov")] bool Yomtov);
}
