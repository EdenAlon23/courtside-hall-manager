using Courtside.Services.Time;

namespace Courtside.Services.Tests;

public sealed class SystemClockTests
{
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void UtcNow_ReturnsTimeFromProvider()
    {
        var now = new DateTimeOffset(2026, 12, 8, 18, 0, 0, TimeSpan.Zero);
        var clock = new SystemClock(new FixedTimeProvider(now));

        Assert.Equal(now, clock.UtcNow);
    }

    [Theory]
    [InlineData(2026, 12, 8, 2)] // winter: UTC+2
    [InlineData(2026, 7, 8, 3)]  // summer (IDT): UTC+3
    public void HallTimeZone_IsJerusalem_WithDaylightSaving(int year, int month, int day, int expectedOffsetHours)
    {
        var clock = new SystemClock(TimeProvider.System);
        var utc = new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero);

        var offset = clock.HallTimeZone.GetUtcOffset(utc);

        Assert.Equal(TimeSpan.FromHours(expectedOffsetHours), offset);
    }
}
