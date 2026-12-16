using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Services.Bookings;

namespace Courtside.Services.Tests;

public sealed class CourtAreaTests
{
    [Theory]
    [InlineData(CourtArea.Full, CourtArea.Full, true)]
    [InlineData(CourtArea.Full, CourtArea.HalfA, true)]
    [InlineData(CourtArea.HalfB, CourtArea.Full, true)]
    [InlineData(CourtArea.HalfA, CourtArea.HalfA, true)]
    [InlineData(CourtArea.HalfA, CourtArea.HalfB, false)]
    public void Overlap_FullBlocksEverything_HalvesOnlyThemselves(CourtArea a, CourtArea b, bool expected)
    {
        Assert.Equal(expected, CourtAreas.Overlap(a, b));
        Assert.Equal(expected, CourtAreas.Overlap(b, a));
    }

    [Fact]
    public void HalfCourt_CostsHalf_IncludingPeakMinutes()
    {
        var court = new Court { Name = "C1", HourlyRate = 180m, PeakHourlyRate = 220m };
        var settings = new HallSettings { Name = "Test" }; // peak 17-22
        var start = new DateTime(2027, 1, 11, 16, 0, 0);

        Assert.Equal(400m, BookingRules.CalculatePrice(court, settings, start, 120, CourtArea.Full));
        Assert.Equal(200m, BookingRules.CalculatePrice(court, settings, start, 120, CourtArea.HalfB));
    }

    [Fact]
    public void Clashes_NeedsSameCourt_OverlappingTime_AndOverlappingArea()
    {
        var court = Guid.NewGuid();
        var start = new DateTimeOffset(2027, 1, 11, 18, 0, 0, TimeSpan.Zero);
        var busy = new BusyRangeDto(court, start, start.AddHours(1), CourtArea.HalfA);

        Assert.True(BookingRules.Clashes(busy, court, CourtArea.Full, start, start.AddHours(1)));
        Assert.False(BookingRules.Clashes(busy, court, CourtArea.HalfB, start, start.AddHours(1)));
        Assert.False(BookingRules.Clashes(busy, Guid.NewGuid(), CourtArea.HalfA, start, start.AddHours(1)));
        Assert.False(BookingRules.Clashes(busy, court, CourtArea.HalfA, start.AddHours(1), start.AddHours(2)));
    }
}
