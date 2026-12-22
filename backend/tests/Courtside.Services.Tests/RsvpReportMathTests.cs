using Courtside.Services.Reports;

namespace Courtside.Services.Tests;

public sealed class RsvpReportMathTests
{
    [Fact]
    public void Rate_IsNull_WhenThereAreNoEvents()
    {
        Assert.Null(RsvpReportMath.Rate(0, 0));
        Assert.Null(RsvpReportMath.Rate(3, 0));
    }

    [Theory]
    [InlineData(5, 8, 0.625)]
    [InlineData(7, 8, 0.875)]
    [InlineData(1, 3, 0.3333)]
    [InlineData(0, 4, 0.0)]
    [InlineData(4, 4, 1.0)]
    public void Rate_IsTheRatio_RoundedToFourDigits(int numerator, int eventCount, double expected)
    {
        Assert.Equal(expected, RsvpReportMath.Rate(numerator, eventCount));
    }
}
