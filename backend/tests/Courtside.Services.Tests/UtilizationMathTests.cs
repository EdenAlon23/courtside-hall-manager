using Courtside.Services.Reports;

namespace Courtside.Services.Tests;

public sealed class UtilizationMathTests
{
    [Fact]
    public void TotalOpenHours_HandlesHalfHourOpenAndClose()
    {
        Assert.Equal(15.5, UtilizationMath.TotalOpenHours(new TimeOnly(7, 30), new TimeOnly(23, 0)));
        Assert.Equal(16.0, UtilizationMath.TotalOpenHours(new TimeOnly(7, 0), new TimeOnly(23, 0)));
    }

    [Fact]
    public void OpenHoursOfDay_HalfHourOpen_GivesPartialFirstAndFullLastHour()
    {
        var hours = UtilizationMath.OpenHoursOfDay(new TimeOnly(7, 30), new TimeOnly(23, 0));

        Assert.Equal(7, hours[0].Hour);
        Assert.Equal(0.5, hours[0].Hours);
        Assert.Equal(22, hours[^1].Hour); // hour 23 has zero overlap and is excluded
        Assert.Equal(1.0, hours[^1].Hours);
        Assert.Equal(16, hours.Count); // 7, 8, ..., 22
    }

    [Fact]
    public void OpenHoursOfDay_HalfHourClose_GivesPartialLastHour()
    {
        var hours = UtilizationMath.OpenHoursOfDay(new TimeOnly(7, 0), new TimeOnly(22, 30));

        Assert.Equal(22, hours[^1].Hour);
        Assert.Equal(0.5, hours[^1].Hours);
    }

    [Fact]
    public void SplitByHour_BookingAcrossTwoHours_SplitsByTheHourBoundary()
    {
        // 18:30-20:00 adds 0.5 to hour 18 and 1 to hour 19 (contract example).
        var shares = UtilizationMath.SplitByHour(18.5, 20.0, new TimeOnly(7, 0), new TimeOnly(23, 0)).ToList();

        Assert.Equal(2, shares.Count);
        Assert.Equal(18, shares[0].Hour);
        Assert.Equal(0.5, shares[0].Hours, 10);
        Assert.Equal(19, shares[1].Hour);
        Assert.Equal(1.0, shares[1].Hours, 10);
    }

    [Fact]
    public void SplitByHour_IgnoresTimeOutsideOpeningHours()
    {
        // A booking that somehow starts before opening and ends after closing is clipped to the open window.
        var shares = UtilizationMath.SplitByHour(5.0, 23.5, new TimeOnly(7, 0), new TimeOnly(23, 0)).ToList();

        Assert.Equal(7, shares[0].Hour);
        Assert.Equal(22, shares[^1].Hour);
        Assert.Equal(16, shares.Sum(s => s.Hours), 10);
    }

    [Fact]
    public void SplitByHour_EntirelyOutsideOpeningHours_YieldsNothing()
    {
        Assert.Empty(UtilizationMath.SplitByHour(0, 6, new TimeOnly(7, 0), new TimeOnly(23, 0)));
    }

    [Theory]
    [InlineData(15.456, 15.46)]
    [InlineData(9.004, 9.0)]
    public void RoundHours_RoundsToTwoDigits(double input, double expected)
    {
        Assert.Equal(expected, UtilizationMath.RoundHours(input));
    }

    [Fact]
    public void Utilization_IsZero_WhenNothingIsAvailable()
    {
        Assert.Equal(0, UtilizationMath.Utilization(5, 0));
    }

    [Theory]
    [InlineData(310.5, 1488, 0.2087)]
    [InlineData(120, 496, 0.2419)]
    [InlineData(9.5, 15, 0.6333)]
    public void Utilization_IsTheRatio_RoundedToFourDigits(double booked, double available, double expected)
    {
        Assert.Equal(expected, UtilizationMath.Utilization(booked, available));
    }
}
