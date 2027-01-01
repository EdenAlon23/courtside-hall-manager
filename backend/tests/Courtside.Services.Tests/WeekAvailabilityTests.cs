using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Bookings;

namespace Courtside.Services.Tests;

/// <summary>
/// The week-availability contract: pure slot-level rules and the hour roll-up, plus <see cref="WeekAvailabilityService"/>
/// itself end-to-end against hand-rolled fakes (no DB) for validation, range and not-found rules.
/// </summary>
public sealed class WeekAvailabilityTests
{
    private static readonly Guid Court = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2027, 1, 10, 8, 0, 0, TimeSpan.Zero);

    private static SlotAvailability.Result Evaluate(IReadOnlyCollection<BusyRangeDto> busy, bool allowsHalf, DateTimeOffset start, DateTimeOffset end) =>
        SlotAvailability.Evaluate(busy, Court, allowsHalf, start, end, Now);

    [Fact]
    public void FreeSlot_InTheFuture_WithNoBooking()
    {
        var slot = Evaluate([], allowsHalf: true, Now.AddHours(1), Now.AddHours(2));

        Assert.True(slot.FullFree);
        Assert.False(slot.FullBooked);
    }

    [Fact]
    public void PastSlot_IsNeverFree_EvenWithoutABooking()
    {
        var slot = Evaluate([], allowsHalf: true, Now.AddHours(-2), Now.AddHours(-1));

        Assert.False(slot.FullFree);
        Assert.False(slot.FullBooked);
    }

    [Fact]
    public void FullBooking_BlocksBothHalves_ButHalfBookingFreesTheOtherHalf()
    {
        var start = Now.AddHours(1);
        var end = Now.AddHours(2);
        var fullBusy = new[] { new BusyRangeDto(Court, start, end, CourtArea.Full) };
        var halfABusy = new[] { new BusyRangeDto(Court, start, end, CourtArea.HalfA) };

        var underFull = Evaluate(fullBusy, allowsHalf: true, start, end);
        Assert.False(underFull.FullFree);
        Assert.False(underFull.HalfAFree);
        Assert.False(underFull.HalfBFree);

        var underHalfA = Evaluate(halfABusy, allowsHalf: true, start, end);
        Assert.False(underHalfA.FullFree);
        Assert.False(underHalfA.HalfAFree);
        Assert.True(underHalfA.HalfBFree);
        Assert.True(underHalfA.HalfABooked);
        Assert.False(underHalfA.HalfBBooked);
    }

    [Fact]
    public void CourtWithoutHalfBooking_NeverReportsHalvesAsFree()
    {
        var slot = Evaluate([], allowsHalf: false, Now.AddHours(1), Now.AddHours(2));

        Assert.True(slot.FullFree);
        Assert.False(slot.HalfAFree);
        Assert.False(slot.HalfBFree);
    }

    private static SlotAvailability.Result Free => new(true, true, true, false, false, false);
    private static SlotAvailability.Result Taken => new(false, false, false, true, false, false);
    private static SlotAvailability.Result HalfBooked => new(false, false, true, false, true, false);
    private static SlotAvailability.Result PastNoBooking => SlotAvailability.Result.Unavailable;

    [Fact]
    public void Hour_WhereEverySlotIsFree_IsFree()
    {
        Assert.Equal(HourAvailabilityStatus.Free, WeekAvailabilityService.HourStatus([Free, Free]));
    }

    [Fact]
    public void Hour_FullyBooked_WithNothingBookable_IsTaken()
    {
        Assert.Equal(HourAvailabilityStatus.Taken, WeekAvailabilityService.HourStatus([Taken, Taken]));
    }

    [Fact]
    public void Hour_NothingBookable_AndNoBooking_IsUnavailable()
    {
        Assert.Equal(HourAvailabilityStatus.Unavailable, WeekAvailabilityService.HourStatus([PastNoBooking, PastNoBooking]));
    }

    [Fact]
    public void Hour_WithAHalfBookingLeavingTheOtherHalfFree_IsPartial()
    {
        Assert.Equal(HourAvailabilityStatus.Partial, WeekAvailabilityService.HourStatus([HalfBooked, HalfBooked]));
    }

    [Fact]
    public void Hour_MixingAFreeSlotAndATakenSlot_IsPartial()
    {
        Assert.Equal(HourAvailabilityStatus.Partial, WeekAvailabilityService.HourStatus([Free, Taken]));
    }

    [Fact]
    public void Hour_WithOnlyOneFreeSlot_AmongOthers_IsStillPartial_NotFree()
    {
        // Rule: "Free" requires *every* slot bookable for the whole court; one Taken slot is enough to demote the hour.
        Assert.Equal(HourAvailabilityStatus.Partial, WeekAvailabilityService.HourStatus([Free, Free, Taken]));
    }

    /// <summary>
    /// End-to-end through <see cref="WeekAvailabilityService"/> with hand-rolled fakes (no DB), so the service's own
    /// validation/orchestration is covered, not only the pure helpers above.
    /// </summary>
    private sealed class FakeClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow { get; } = utcNow;
        public TimeZoneInfo HallTimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");
    }

    private sealed class FakeCourtRepository(Court court) : ICourtRepository
    {
        public Task<Court?> GetByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(id == court.Id ? court : null);
        public Task<IReadOnlyList<Court>> ListAsync(bool includeInactive, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken ct) => throw new NotSupportedException();
        public void Add(Court court) => throw new NotSupportedException();
        public void Remove(Court court) => throw new NotSupportedException();
    }

    private sealed class FakeHallSettingsRepository(HallSettings settings) : IHallSettingsRepository
    {
        public Task<HallSettings> GetAsync(CancellationToken ct) => Task.FromResult(settings);
    }

    private sealed class FakeBookingRepository(IReadOnlyList<BusyRangeDto> busy) : IBookingRepository
    {
        public Task<IReadOnlyList<BusyRangeDto>> GetBusyRangesAsync(
            IReadOnlyCollection<Guid> courtIds, DateTimeOffset fromUtc, DateTimeOffset toUtc, Guid? excludeBookingId, CancellationToken ct) =>
            Task.FromResult(busy);

        public Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<Booking>> ListAsync(BookingQuery query, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CountActiveStartingAsync(BookingQuery query, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CountUpcomingPrivateAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<Booking>> ListUpcomingPrivateForUpdateAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CountPendingAsync(DateTimeOffset nowUtc, CancellationToken ct) => throw new NotSupportedException();
        public Task LockCourtsAsync(IReadOnlyCollection<Guid> courtIds, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<Booking>> ListWithOutstandingBalanceAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<BusyRangeDto>> ListForUtilizationAsync(IReadOnlyCollection<Guid> courtIds, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<bool> AnyForCourtAsync(Guid courtId, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> AnyUpcomingHalfBookingsAsync(Guid courtId, DateTimeOffset nowUtc, CancellationToken ct) => throw new NotSupportedException();
        public void Add(Booking booking) => throw new NotSupportedException();
        public void AddSeries(RecurringSeries series) => throw new NotSupportedException();
        public void AddPayment(Payment payment) => throw new NotSupportedException();
    }

    /// <summary>Same as <see cref="FakeBookingRepository"/> but counts calls, to pin rule 3 (one query for the whole week).</summary>
    private sealed class CountingBookingRepository : IBookingRepository
    {
        public int CallCount { get; private set; }

        public Task<IReadOnlyList<BusyRangeDto>> GetBusyRangesAsync(
            IReadOnlyCollection<Guid> courtIds, DateTimeOffset fromUtc, DateTimeOffset toUtc, Guid? excludeBookingId, CancellationToken ct)
        {
            CallCount++;
            return Task.FromResult<IReadOnlyList<BusyRangeDto>>([]);
        }

        public Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<Booking>> ListAsync(BookingQuery query, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CountActiveStartingAsync(BookingQuery query, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CountUpcomingPrivateAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<Booking>> ListUpcomingPrivateForUpdateAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CountPendingAsync(DateTimeOffset nowUtc, CancellationToken ct) => throw new NotSupportedException();
        public Task LockCourtsAsync(IReadOnlyCollection<Guid> courtIds, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<Booking>> ListWithOutstandingBalanceAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<BusyRangeDto>> ListForUtilizationAsync(IReadOnlyCollection<Guid> courtIds, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<bool> AnyForCourtAsync(Guid courtId, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> AnyUpcomingHalfBookingsAsync(Guid courtId, DateTimeOffset nowUtc, CancellationToken ct) => throw new NotSupportedException();
        public void Add(Booking booking) => throw new NotSupportedException();
        public void AddSeries(RecurringSeries series) => throw new NotSupportedException();
        public void AddPayment(Payment payment) => throw new NotSupportedException();
    }

    private static Court NewCourt(bool allowsHalfBooking = true) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Test Court",
        HourlyRate = 100m,
        AllowsHalfBooking = allowsHalfBooking,
        IsActive = true,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    private static HallSettings NewSettings(TimeOnly open, TimeOnly close, int slotMinutes = 30) => new()
    {
        Name = "Hall",
        OpenTime = open,
        CloseTime = close,
        SlotMinutes = slotMinutes,
    };

    private static WeekAvailabilityService NewService(Court court, HallSettings settings, IReadOnlyList<BusyRangeDto> busy, DateTimeOffset now) =>
        new(new FakeBookingRepository(busy), new FakeCourtRepository(court), new FakeHallSettingsRepository(settings), new FakeClock(now));

    [Fact]
    public async Task GetAsync_StartAtDateOnlyMaxValue_Returns400WithStartKey_InsteadOfThrowing()
    {
        // Known bug: start.AddDays(6) computed before the range check overflowed DateOnly and answered 500.
        var court = NewCourt();
        var service = NewService(court, NewSettings(new TimeOnly(7, 0), new TimeOnly(23, 0)), [], Now);

        var ex = await Assert.ThrowsAsync<RequestValidationException>(
            () => service.GetAsync(DateOnly.MaxValue, court.Id, CancellationToken.None));

        Assert.True(ex.Errors.ContainsKey("start"));
    }

    [Fact]
    public async Task GetAsync_WholeWeekWithin365Days_Succeeds()
    {
        // start itself is 359 days ahead, so the last day of the week (start+6) lands exactly on the 365-day edge.
        var court = NewCourt();
        var today = DateOnly.FromDateTime(BookingRules.ToLocal(Now, TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem")));
        var service = NewService(court, NewSettings(new TimeOnly(7, 0), new TimeOnly(23, 0)), [], Now);

        var result = await service.GetAsync(today.AddDays(359), court.Id, CancellationToken.None);

        Assert.Equal(7, result.Days.Count);
    }

    [Fact]
    public async Task GetAsync_StartItselfInRange_ButEndOfWeekOver365Days_Returns400WithStartKey()
    {
        // Rule: "All 7 days must be within 365 days of today", not only the start day. start+6 here is 366 days ahead.
        var court = NewCourt();
        var today = DateOnly.FromDateTime(BookingRules.ToLocal(Now, TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem")));
        var service = NewService(court, NewSettings(new TimeOnly(7, 0), new TimeOnly(23, 0)), [], Now);

        var ex = await Assert.ThrowsAsync<RequestValidationException>(
            () => service.GetAsync(today.AddDays(360), court.Id, CancellationToken.None));

        Assert.True(ex.Errors.ContainsKey("start"));
    }

    [Fact]
    public async Task GetAsync_UnknownCourtId_ThrowsNotFound()
    {
        var court = NewCourt();
        var today = DateOnly.FromDateTime(BookingRules.ToLocal(Now, TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem")));
        var service = NewService(court, NewSettings(new TimeOnly(7, 0), new TimeOnly(23, 0)), [], Now);

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetAsync(today, Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task GetAsync_InactiveCourt_ThrowsNotFound()
    {
        // Rule: "courtId is not an active court" -> 404, same as an unknown id.
        var court = NewCourt();
        court.IsActive = false;
        var today = DateOnly.FromDateTime(BookingRules.ToLocal(Now, TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem")));
        var service = NewService(court, NewSettings(new TimeOnly(7, 0), new TimeOnly(23, 0)), [], Now);

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetAsync(today, court.Id, CancellationToken.None));
    }

    [Fact]
    public async Task GetAsync_LoadsBusyRangesOnce_ForTheWholeWeek_NotOncePerDay()
    {
        // Rule 3: "The bookings of the whole week are read with one query, not one per day."
        var court = NewCourt();
        var today = DateOnly.FromDateTime(BookingRules.ToLocal(Now, TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem")));
        var countingBookings = new CountingBookingRepository();
        var service = new WeekAvailabilityService(
            countingBookings, new FakeCourtRepository(court), new FakeHallSettingsRepository(NewSettings(new TimeOnly(7, 0), new TimeOnly(23, 0))), new FakeClock(Now));

        await service.GetAsync(today, court.Id, CancellationToken.None);

        Assert.Equal(1, countingBookings.CallCount);
    }

    [Fact]
    public async Task GetAsync_EveryDay_HasTheSameHoursInOrder()
    {
        // "Every day has the same hours: each clock hour in which the hall is open, in order."
        var court = NewCourt();
        var today = DateOnly.FromDateTime(BookingRules.ToLocal(Now, TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem")));
        var service = NewService(court, NewSettings(new TimeOnly(7, 0), new TimeOnly(23, 0)), [], Now);

        var result = await service.GetAsync(today, court.Id, CancellationToken.None);

        var expectedHours = result.Days[0].Hours.Select(h => h.Hour).ToArray();
        foreach (var day in result.Days)
        {
            Assert.Equal(expectedHours, day.Hours.Select(h => h.Hour).ToArray());
        }
    }

    [Fact]
    public async Task GetAsync_Returns7DaysInOrder_StartingOnTheGivenDate()
    {
        var court = NewCourt();
        var start = DateOnly.FromDateTime(BookingRules.ToLocal(Now, TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem")));
        var service = NewService(court, NewSettings(new TimeOnly(7, 0), new TimeOnly(23, 0)), [], Now);

        var result = await service.GetAsync(start, court.Id, CancellationToken.None);

        Assert.Equal(start, result.Start);
        Assert.Equal(court.Id, result.CourtId);
        Assert.Equal(court.Name, result.CourtName);
        Assert.Equal(court.AllowsHalfBooking, result.AllowsHalfBooking);
        Assert.Equal(7, result.Days.Count);
        for (var i = 0; i < 7; i++)
        {
            Assert.Equal(start.AddDays(i), result.Days[i].Date);
        }
    }

    [Fact]
    public async Task GetAsync_WhenHallOpensAt0730_HourSevenCoversOnlyTheHalfHour()
    {
        // Rule 4: "If the hall opens at 07:30, hour 7 covers only 07:30-08:00." A booking spanning exactly that
        // one slot must make the whole hour Taken, proving the bucket holds just that slot and not a second
        // (non-existent) 07:00-07:30 slot.
        var court = NewCourt();
        var settings = NewSettings(new TimeOnly(7, 30), new TimeOnly(9, 0));
        var start = DateOnly.FromDateTime(BookingRules.ToLocal(Now, TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem")));
        var hallTz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");
        var slotStartUtc = BookingRules.TryToUtc(start.ToDateTime(new TimeOnly(7, 30)), hallTz)!.Value;
        var busy = new[] { new BusyRangeDto(court.Id, slotStartUtc, slotStartUtc.AddMinutes(30), CourtArea.Full) };
        var service = NewService(court, settings, busy, Now);

        var result = await service.GetAsync(start, court.Id, CancellationToken.None);

        var day = result.Days[0];
        var hour7 = day.Hours.Single(h => h.Hour == 7);
        Assert.Equal(HourAvailabilityStatus.Taken, hour7.Status);
    }

    [Fact]
    public async Task GetAsync_WhenHallOpensAt0730_With60MinuteSlots_HourNineIncludesTheOverlappingSlot()
    {
        // Known bug: hours were grouped by the hour a slot *starts* in, so an 08:30-09:30 slot (60-minute slots,
        // opening 07:30) was only counted in hour 8, even though it also overlaps hour 9 (09:00-10:00). A slot must
        // count in every clock hour it overlaps.
        var court = NewCourt();
        var settings = NewSettings(new TimeOnly(7, 30), new TimeOnly(9, 30), slotMinutes: 60);
        var hallTz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");
        // Tomorrow, not today: every slot must be in the future (otherwise the unbooked first slot would come out
        // Unavailable instead of Free, which is not what this test is pinning).
        var start = DateOnly.FromDateTime(BookingRules.ToLocal(Now, hallTz)).AddDays(1);
        // The second slot, 08:30-09:30, is fully booked: it must make both hour 8 and hour 9 reflect the booking.
        var secondSlotStartUtc = BookingRules.TryToUtc(start.ToDateTime(new TimeOnly(8, 30)), hallTz)!.Value;
        var busy = new[] { new BusyRangeDto(court.Id, secondSlotStartUtc, secondSlotStartUtc.AddMinutes(60), CourtArea.Full) };
        var service = NewService(court, settings, busy, Now);

        var result = await service.GetAsync(start, court.Id, CancellationToken.None);

        var day = result.Days[0];
        Assert.Equal([7, 8, 9], day.Hours.Select(h => h.Hour).ToArray());
        // Hour 9 (09:00-10:00) only ever overlaps the booked second slot: the bug this pins would leave it Free.
        Assert.Equal(HourAvailabilityStatus.Taken, day.Hours.Single(h => h.Hour == 9).Status);
        // Hour 8 (08:00-09:00) overlaps both the free first slot and the booked second slot: something is still
        // bookable (the first slot) but not everything, so Partial, not Free and not Taken.
        Assert.Equal(HourAvailabilityStatus.Partial, day.Hours.Single(h => h.Hour == 8).Status);
        // Hour 7 only ever saw the first (free) slot, 07:30-08:30: unaffected by the second slot's booking.
        Assert.Equal(HourAvailabilityStatus.Free, day.Hours.Single(h => h.Hour == 7).Status);
    }

    [Fact]
    public async Task GetAsync_NoBookingDetailsOrNames_OnlyDateHourAndStatus()
    {
        // Rule 2: "No booking details, names or teams are in the response." The DTO shape itself enforces this
        // (WeekHourStatusDto only has Hour/Status), this test pins that shape so a future change is caught.
        var hourProperties = typeof(WeekHourStatusDto).GetProperties().Select(p => p.Name).OrderBy(n => n).ToArray();
        var dayProperties = typeof(WeekDayAvailabilityDto).GetProperties().Select(p => p.Name).OrderBy(n => n).ToArray();

        Assert.Equal(["Hour", "Status"], hourProperties);
        Assert.Equal(["Date", "Hours"], dayProperties);
    }
}
