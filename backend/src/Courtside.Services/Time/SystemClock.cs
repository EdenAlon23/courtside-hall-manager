using Courtside.Core.Abstractions;

namespace Courtside.Services.Time;

public sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    private const string HallTimeZoneId = "Asia/Jerusalem";

    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();

    public TimeZoneInfo HallTimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById(HallTimeZoneId);
}
