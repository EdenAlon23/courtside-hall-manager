using Courtside.Core.Exceptions;
using Courtside.Services.Validation;

namespace Courtside.Services.Time;

/// <summary>
/// The calendar years the hall works with. Requests may carry any date .NET can parse, but date arithmetic near
/// 0001-01-01 or 9999-12-31 overflows (an unhandled 500), so dates outside this window are refused as a 400 first.
/// </summary>
internal static class SupportedDates
{
    public const int MinYear = 2000;
    public const int MaxYear = 2100;

    public static bool IsSupported(int year) => year is >= MinYear and <= MaxYear;

    public static void EnsureSupported(string field, DateOnly date) => EnsureSupported(field, date.Year);

    public static void EnsureSupported(string field, DateTimeOffset date) => EnsureSupported(field, date.Year);

    public static void EnsureSupported(string field, int year)
    {
        if (!IsSupported(year))
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { [field] = [ServerText.Localize(ServerText.DateOutOfRange)] });
        }
    }
}
