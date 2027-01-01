using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Services.Bookings;
using Courtside.Services.Validation;

namespace Courtside.Services.Tests;

public sealed class BookingRulesTests
{
    private static readonly TimeZoneInfo Israel = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");
    private static readonly DateTimeOffset Now = new(2027, 1, 10, 8, 0, 0, TimeSpan.Zero); // 10:00 in Israel (winter, UTC+2)

    private static HallSettings Settings() => new() { Name = "Test" }; // 07:00-23:00, slot 30, min 60, peak 17-22

    private static Court Court() => new() { Name = "C1", HourlyRate = 180m, PeakHourlyRate = 220m };

    [Fact]
    public void ValidWindow_HasNoErrors()
    {
        var errors = BookingRules.ValidateWindow(new DateTime(2027, 1, 11, 20, 0, 0), 120, Settings(), Now, Israel);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(6, 30, 60, "startLocal")]    // before opening
    [InlineData(22, 30, 60, "startLocal")]   // ends 23:30, after closing
    [InlineData(20, 15, 60, "startLocal")]   // off the 30-minute grid
    [InlineData(20, 0, 30, "durationMinutes")] // shorter than the 60-minute minimum
    [InlineData(20, 0, 90 + 15, "durationMinutes")] // not a multiple of 30
    public void InvalidWindow_ReportsTheField(int hour, int minute, int duration, string field)
    {
        var errors = BookingRules.ValidateWindow(new DateTime(2027, 1, 11, hour, minute, 0), duration, Settings(), Now, Israel);

        Assert.True(errors.ContainsKey(field));
    }

    [Theory]
    [InlineData(1)] // one tick
    [InlineData(9 * TimeSpan.TicksPerMillisecond / 10)] // 0.0009 s: less than a millisecond, so Millisecond is 0
    [InlineData(TimeSpan.TicksPerSecond)]
    public void AStartThatIsNotAWholeMinute_IsRejected(long ticks)
    {
        var errors = BookingRules.ValidateWindow(new DateTime(2027, 1, 11, 20, 0, 0).AddTicks(ticks), 60, Settings(), Now, Israel);

        Assert.True(errors.ContainsKey("startLocal"));
    }

    [Fact]
    public void PastStart_IsRejected_UnlessPastCheckIsOff()
    {
        var earlierToday = new DateTime(2027, 1, 10, 9, 0, 0); // 09:00 local < 10:00 local "now"

        Assert.True(BookingRules.ValidateWindow(earlierToday, 60, Settings(), Now, Israel).ContainsKey("startLocal"));
        Assert.Empty(BookingRules.ValidateWindow(earlierToday, 60, Settings(), Now, Israel, checkPast: false));
    }

    [Theory]
    [InlineData(366, false)]
    [InlineData(367, true)]
    public void Horizon_IsAYearAhead(int daysAhead, bool expected) =>
        Assert.Equal(expected, BookingRules.IsBeyondHorizon(Now.AddDays(daysAhead), Now));

    [Fact]
    public void LocalToUtc_UsesWinterAndSummerOffsets()
    {
        Assert.Equal(new DateTimeOffset(2027, 1, 11, 18, 0, 0, TimeSpan.Zero), BookingRules.TryToUtc(new DateTime(2027, 1, 11, 20, 0, 0), Israel));
        Assert.Equal(new DateTimeOffset(2027, 7, 11, 17, 0, 0, TimeSpan.Zero), BookingRules.TryToUtc(new DateTime(2027, 7, 11, 20, 0, 0), Israel));
    }

    [Fact]
    public void LocalTimeInsideSpringForwardGap_IsInvalid()
    {
        // Israel moves clocks from 02:00 to 03:00 on the Friday before the last Sunday of March (2027-03-26).
        Assert.Null(BookingRules.TryToUtc(new DateTime(2027, 3, 26, 2, 30, 0), Israel));
    }

    [Fact]
    public void LocalAndUtc_RoundTrip()
    {
        var local = new DateTime(2027, 10, 5, 19, 30, 0);
        var utc = BookingRules.TryToUtc(local, Israel)!.Value;

        Assert.Equal(local, BookingRules.ToLocal(utc, Israel));
    }

    [Theory]
    [InlineData(10, 120, 360.00)] // all regular: 2h x 180
    [InlineData(18, 120, 440.00)] // all peak: 2h x 220
    [InlineData(16, 120, 400.00)] // 1h regular + 1h peak
    [InlineData(21, 90, 310.00)]  // 1h peak (21-22) + 30m regular = 220 + 90
    public void Price_SplitsRegularAndPeakMinutes(int hour, int duration, decimal expected)
    {
        var price = BookingRules.CalculatePrice(Court(), Settings(), new DateTime(2027, 1, 11, hour, 0, 0), duration);

        Assert.Equal(expected, price);
    }

    [Fact]
    public void Price_WithoutPeakRate_UsesRegularRate()
    {
        var court = new Court { Name = "C3", HourlyRate = 100m };

        Assert.Equal(200m, BookingRules.CalculatePrice(court, Settings(), new DateTime(2027, 1, 11, 18, 0, 0), 120));
    }

    [Theory]
    [InlineData(23, true)]
    [InlineData(24, false)]
    [InlineData(48, false)]
    public void LateCancellation_IsLessThanTheConfiguredHours(int hoursBeforeStart, bool expectedLate)
    {
        Assert.Equal(expectedLate, BookingRules.IsLateCancellation(Now.AddHours(hoursBeforeStart), Now, 24));
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, 3, true)]
    [InlineData(BookingStatus.Confirmed, 48, false)]
    [InlineData(BookingStatus.Pending, 3, false)] // never confirmed, so never late
    public void LateCancellation_OnlyCountsForAConfirmedBooking(BookingStatus status, int hoursBeforeStart, bool expectedLate)
    {
        var booking = new Booking { Status = status, StartUtc = Now.AddHours(hoursBeforeStart) };

        Assert.Equal(expectedLate, BookingRules.IsLateCancellation(booking, Now, 24));
    }

    [Theory]
    [InlineData(UserRole.Player, 4, false)]
    [InlineData(UserRole.Player, 5, true)]
    [InlineData(UserRole.Player, 12, true)]
    [InlineData(UserRole.Coach, 50, false)]
    [InlineData(UserRole.Admin, 50, false)]
    public void UpcomingLimit_IsFive_AndOnlyForPlayers(UserRole role, int upcoming, bool expected)
    {
        Assert.Equal(expected, BookingRules.IsAtUpcomingLimit(role, upcoming));
        Assert.Contains($" {BookingRules.MaxUpcomingPerPlayer} ", ServerText.TooManyUpcomingBookings, StringComparison.Ordinal);
    }

    [Fact]
    public void BackToBackRanges_DoNotOverlap()
    {
        var a = new DateTimeOffset(2027, 1, 11, 18, 0, 0, TimeSpan.Zero);

        Assert.False(BookingRules.Overlaps(a, a.AddHours(1), a.AddHours(1), a.AddHours(2)));
        Assert.True(BookingRules.Overlaps(a, a.AddHours(1), a.AddMinutes(30), a.AddHours(2)));
    }

    [Fact]
    public void IsMove_IsAboutThePlaceAndTheTime_NotTheNotes()
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");
        var start = new DateTime(2027, 1, 4, 20, 0, 0);
        var startUtc = BookingRules.TryToUtc(start, tz)!.Value;
        var booking = new Core.Entities.Booking
        {
            CourtId = Guid.NewGuid(),
            Area = Core.Enums.CourtArea.HalfA,
            StartUtc = startUtc,
            EndUtc = startUtc.AddMinutes(90),
            Notes = "old",
        };
        var same = new Core.Dtos.UpdateBookingRequest(booking.CourtId, start, 90, "new", Core.Enums.CourtArea.HalfA);

        Assert.False(BookingRules.IsMove(booking, same, tz));
        Assert.True(BookingRules.IsMove(booking, same with { CourtId = Guid.NewGuid() }, tz));
        Assert.True(BookingRules.IsMove(booking, same with { Area = Core.Enums.CourtArea.HalfB }, tz));
        Assert.True(BookingRules.IsMove(booking, same with { StartLocal = start.AddMinutes(30) }, tz));
        Assert.True(BookingRules.IsMove(booking, same with { DurationMinutes = 60 }, tz));
    }

    [Theory]
    // practice and new booking as minutes from the old booking's start (the old booking is 0-120), then the expected practice
    [InlineData(0, 120, 1440, 1530, 1440, 1530)] // same times as the booking: takes the new ones
    [InlineData(0, 120, 0, 60, 0, 60)] // only shorter
    [InlineData(15, 75, 0, 90, 15, 75)] // edited, and still inside a shorter booking
    [InlineData(15, 75, 1440, 1560, 1455, 1515)] // edited: shifts with the start
    [InlineData(30, 120, 0, 60, 0, 60)] // edited, and no longer fits
    [InlineData(-30, 120, 60, 180, 60, 180)] // began before the booking, so it doesn't fit either
    [InlineData(-30, 120, 0, 120, -30, 120)] // the times did not change (another court): nothing to move
    public void MovePractice_FollowsTheBooking(int start, int end, int newStart, int newEnd, int expectedStart, int expectedEnd)
    {
        var origin = new DateTimeOffset(2027, 1, 4, 18, 0, 0, TimeSpan.Zero);
        (DateTimeOffset, DateTimeOffset) Range(int from, int to) => (origin.AddMinutes(from), origin.AddMinutes(to));

        Assert.Equal(Range(expectedStart, expectedEnd), BookingRules.MovePractice(Range(start, end), Range(0, 120), Range(newStart, newEnd)));
    }
}
