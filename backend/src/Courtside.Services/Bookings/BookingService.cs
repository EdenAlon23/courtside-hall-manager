using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Teams;
using Courtside.Services.Time;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Bookings;

public interface IBookingService
{
    Task<IReadOnlyList<BookingDto>> ListAsync(CurrentUser user, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, Guid? courtId, Guid? teamId, CancellationToken ct);

    /// <summary>Active bookings the caller may see that start between now and <paramref name="untilUtc"/>.</summary>
    Task<int> CountUpcomingAsync(CurrentUser user, DateTimeOffset untilUtc, CancellationToken ct);

    /// <summary>Requests waiting for the hall manager (admin only).</summary>
    Task<int> CountPendingApprovalsAsync(CurrentUser user, CancellationToken ct);
    Task<BookingDetailsDto> GetAsync(CurrentUser user, Guid id, CancellationToken ct);
    Task<BookingDto> CreateAsync(CurrentUser user, CreateBookingRequest request, CancellationToken ct);

    /// <summary>Runs every create rule without saving: price, initial status, availability and alternatives.</summary>
    Task<BookingPreviewDto> PreviewAsync(CurrentUser user, CreateBookingRequest request, CancellationToken ct);
    Task<SeriesResultDto> CreateSeriesAsync(CurrentUser user, CreateSeriesRequest request, bool dryRun, CancellationToken ct);
    Task<BookingDto> UpdateAsync(CurrentUser user, Guid id, UpdateBookingRequest request, CancellationToken ct);
    Task<BookingDto> CancelAsync(CurrentUser user, Guid id, CancelBookingRequest request, CancellationToken ct);

    /// <summary>With <paramref name="version"/>, only the booking exactly as the admin saw it is approved (409 when it changed since).</summary>
    Task<BookingDto> ApproveAsync(CurrentUser user, Guid id, uint? version, CancellationToken ct);
    Task<BookingDto> RejectAsync(CurrentUser user, Guid id, CancelBookingRequest request, CancellationToken ct);
}

internal sealed class BookingService(
    IUserRepository users,
    IBookingRepository bookings,
    ICourtRepository courts,
    ITeamRepository teams,
    IHallSettingsRepository hallSettings,
    ITeamEventRepository teamEvents,
    IUnitOfWork unitOfWork,
    IClock clock,
    IValidator<CreateBookingRequest> createValidator,
    IValidator<UpdateBookingRequest> updateValidator,
    IValidator<CancelBookingRequest> cancelValidator,
    IValidator<CreateSeriesRequest> seriesValidator) : IBookingService
{
    private const int DefaultRangeDays = 7;
    private const int MaxRangeDays = 62;
    private const int MaxAlternatives = 3;

    private TimeZoneInfo Tz => clock.HallTimeZone;

    public async Task<IReadOnlyList<BookingDto>> ListAsync(
        CurrentUser user, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, Guid? courtId, Guid? teamId, CancellationToken ct)
    {
        var now = clock.UtcNow;
        // Npgsql only accepts UTC values, and callers may send times with any offset ("...+02:00").
        var from = (fromUtc ?? now.AddDays(-1)).ToUniversalTime();
        SupportedDates.EnsureSupported("from", from);
        var to = (toUtc ?? from.AddDays(DefaultRangeDays)).ToUniversalTime();
        SupportedDates.EnsureSupported("to", to);
        if (to <= from || (to - from).TotalDays > MaxRangeDays)
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["to"] = [ServerText.Localize("'to' must be after 'from' and the range can be at most {0} days.", MaxRangeDays)],
            });
        }

        var query = VisibleTo(user, from, to, courtId, teamId);
        return [.. (await bookings.ListAsync(query, ct)).Select(b => b.ToDto(user, now, Tz))];
    }

    public async Task<int> CountUpcomingAsync(CurrentUser user, DateTimeOffset untilUtc, CancellationToken ct) =>
        await bookings.CountActiveStartingAsync(VisibleTo(user, clock.UtcNow, untilUtc, null, null), ct);

    public Task<int> CountPendingApprovalsAsync(CurrentUser user, CancellationToken ct) =>
        user.IsAdmin ? bookings.CountPendingAsync(clock.UtcNow, ct) : throw new ForbiddenException();

    /// <summary>BR-05: every booking for an admin; a coach's own and their teams'; only their own for a player.</summary>
    private static BookingQuery VisibleTo(CurrentUser user, DateTimeOffset fromUtc, DateTimeOffset toUtc, Guid? courtId, Guid? teamId) =>
        new(fromUtc, toUtc, courtId, teamId, user.IsAdmin ? null : user.UserId, IncludeCoachedTeams: user.Role == UserRole.Coach);

    public async Task<BookingDetailsDto> GetAsync(CurrentUser user, Guid id, CancellationToken ct)
    {
        var booking = await LoadManageableAsync(user, id, ct);
        return booking.ToDetailsDto(user, clock.UtcNow, Tz);
    }

    public async Task<BookingDto> CreateAsync(CurrentUser user, CreateBookingRequest request, CancellationToken ct)
    {
        await createValidator.EnsureValidAsync(request, ct);
        var settings = await hallSettings.GetAsync(ct);
        var now = clock.UtcNow;
        ThrowIfInvalid(BookingRules.ValidateWindow(request.StartLocal, request.DurationMinutes, settings, now, Tz));

        var court = await GetActiveCourtAsync(request.CourtId, ct);
        EnsureAreaAllowed(court, request.Area);
        var team = request.TeamId is { } teamId ? await GetTeamForAsync(user, teamId, ct) : null;
        var (startUtc, endUtc) = ToUtcRange(request.StartLocal, request.DurationMinutes);

        var bookingId = Guid.CreateVersion7();

        await unitOfWork.ExecuteSeriallyAsync(async opCt =>
        {
            // Lock order: the person, then the court. Whoever waited sees the slot as taken here and gets alternatives.
            if (team is null)
            {
                await EnsureMayBookPrivatelyAsync(user, now, opCt);
            }
            await bookings.LockCourtsAsync([court.Id], opCt);
            await EnsureFreeAsync(court.Id, request.Area, startUtc, endUtc, null, settings, request.StartLocal, request.DurationMinutes, opCt);

            // Ids only: the court and the team were read before this transaction and are not tracked in it.
            bookings.Add(new Booking
            {
                Id = bookingId,
                CourtId = court.Id,
                Area = request.Area,
                TeamId = team?.Id,
                BookedByUserId = user.UserId,
                StartUtc = startUtc,
                EndUtc = endUtc,
                Status = InitialStatus(user, settings),
                Price = BookingRules.CalculatePrice(court, settings, request.StartLocal, request.DurationMinutes, request.Area),
                Notes = Clean(request.Notes),
                CreatedAt = now,
                UpdatedAt = now,
            });

            if (request.CreateTeamEvent && team is not null)
            {
                // D2: the practice shows up in the team's schedule, so players can RSVP. Same transaction as the booking.
                teamEvents.Add(new TeamEvent
                {
                    Id = Guid.CreateVersion7(),
                    TeamId = team.Id,
                    BookingId = bookingId,
                    Type = TeamEventType.Practice,
                    Title = "אימון",
                    StartUtc = startUtc,
                    EndUtc = endUtc,
                    Location = court.Name,
                    CreatedByUserId = user.UserId,
                    CreatedAt = now,
                });
            }
        }, ct);
        return await ReloadDtoAsync(user, bookingId, ct);
    }

    /// <summary>
    /// One private booking at a time per person, so requests sent together can't pass the limit together, and a booking
    /// can't slip in while the account is being deleted (which cancels the private bookings it finds).
    /// </summary>
    private async Task EnsureMayBookPrivatelyAsync(CurrentUser user, DateTimeOffset now, CancellationToken ct)
    {
        var role = await LockActiveBookerAsync(user, ct);
        if (BookingRules.IsAtUpcomingLimit(role, await bookings.CountUpcomingPrivateAsync(user.UserId, now, ct)))
        {
            throw new ConflictException(ServerText.TooManyUpcomingBookings);
        }
    }

    /// <summary>Locks the account and returns its role as it is now: it may have changed since the request was authenticated.</summary>
    private async Task<UserRole> LockActiveBookerAsync(CurrentUser user, CancellationToken ct) =>
        await users.LockBookerAsync(user.UserId, ct) is { IsActive: true } account ? account.Role : throw new AuthenticationFailedException();

    public async Task<BookingPreviewDto> PreviewAsync(CurrentUser user, CreateBookingRequest request, CancellationToken ct)
    {
        await createValidator.EnsureValidAsync(request, ct);
        var settings = await hallSettings.GetAsync(ct);
        ThrowIfInvalid(BookingRules.ValidateWindow(request.StartLocal, request.DurationMinutes, settings, clock.UtcNow, Tz));

        var court = await GetActiveCourtAsync(request.CourtId, ct);
        EnsureAreaAllowed(court, request.Area);
        var team = request.TeamId is { } teamId ? await GetTeamForAsync(user, teamId, ct) : null;
        var (startUtc, endUtc) = ToUtcRange(request.StartLocal, request.DurationMinutes);

        var clashes = await GetClashesAsync(court.Id, request.Area, startUtc, endUtc, null, ct);
        var alternatives = clashes.Count == 0
            ? []
            : await FindAlternativesAsync(court.Id, request.Area, request.StartLocal, request.DurationMinutes, null, settings, ct);

        return new BookingPreviewDto(
            court.Id,
            court.Name,
            request.Area,
            team?.Id,
            team?.Name,
            request.StartLocal,
            request.StartLocal.AddMinutes(request.DurationMinutes),
            request.DurationMinutes,
            BookingRules.CalculatePrice(court, settings, request.StartLocal, request.DurationMinutes, request.Area),
            InitialStatus(user, settings),
            clashes.Count == 0,
            alternatives);
    }

    public async Task<SeriesResultDto> CreateSeriesAsync(CurrentUser user, CreateSeriesRequest request, bool dryRun, CancellationToken ct)
    {
        await seriesValidator.EnsureValidAsync(request, ct);
        var settings = await hallSettings.GetAsync(ct);
        var now = clock.UtcNow;
        var court = await GetActiveCourtAsync(request.CourtId, ct);
        EnsureAreaAllowed(court, request.Area);
        var team = request.TeamId is { } teamId ? await GetTeamForAsync(user, teamId, ct) : null;

        var dates = EnumerateDates(request.FromDate, request.ToDate, request.DayOfWeek).ToList();
        if (dates.Count == 0)
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["dayOfWeek"] = ["The selected range does not contain this day of the week."],
            });
        }

        // Time of day and length are identical for every occurrence, so validate the grid/hours once (without the "past" rule).
        var firstStart = dates[0].ToDateTime(request.StartTime);
        ThrowIfInvalid(BookingRules.ValidateWindow(firstStart, request.DurationMinutes, settings, now, Tz, checkPast: false));

        var spanStart = ToUtcRange(firstStart, request.DurationMinutes).StartUtc;
        var (lastStart, spanEnd) = ToUtcRange(dates[^1].ToDateTime(request.StartTime), request.DurationMinutes);
        if (BookingRules.IsBeyondHorizon(lastStart, now))
        {
            // checkPast: false skips this rule too, and it has to hold for the last date, not only the first.
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                [BookingRules.IsBeyondHorizon(spanStart, now) ? "fromDate" : "toDate"] = [ServerText.Localize(ServerText.BookingTooFarAhead)],
            });
        }
        var busy = await bookings.GetBusyRangesAsync([court.Id], spanStart, spanEnd, null, ct);

        var occurrences = new List<(SeriesOccurrenceDto Dto, DateTimeOffset StartUtc, DateTimeOffset EndUtc)>();
        foreach (var date in dates)
        {
            var startLocal = date.ToDateTime(request.StartTime);
            var endLocal = startLocal.AddMinutes(request.DurationMinutes);
            if (BookingRules.TryToUtc(startLocal, Tz) is not { } startUtc)
            {
                continue;
            }
            var endUtc = startUtc.AddMinutes(request.DurationMinutes);
            var state = startUtc <= now
                ? SeriesOccurrenceState.Past
                : busy.Any(b => BookingRules.Clashes(b, court.Id, request.Area, startUtc, endUtc))
                    ? SeriesOccurrenceState.Conflict
                    : SeriesOccurrenceState.Available;
            occurrences.Add((new SeriesOccurrenceDto(date, startLocal, endLocal, state), startUtc, endUtc));
        }

        var price = BookingRules.CalculatePrice(court, settings, firstStart, request.DurationMinutes, request.Area);
        var occurrenceDtos = occurrences.Select(o => o.Dto).ToList();
        if (dryRun)
        {
            return new SeriesResultDto(null, true, price, occurrenceDtos, []);
        }

        var available = occurrences.Where(o => o.Dto.State == SeriesOccurrenceState.Available).ToList();
        if (available.Count == 0)
        {
            throw new ConflictException("None of the dates in this series are available.");
        }

        var series = new RecurringSeries
        {
            Id = Guid.CreateVersion7(),
            CourtId = court.Id,
            TeamId = team?.Id,
            DayOfWeek = request.DayOfWeek,
            LocalStartTime = request.StartTime,
            DurationMinutes = request.DurationMinutes,
            Area = request.Area,
            FromDate = request.FromDate,
            ToDate = request.ToDate,
            CreatedByUserId = user.UserId,
            CreatedAt = now,
        };

        var status = InitialStatus(user, settings);
        var created = new List<Booking>();
        foreach (var (_, startUtc, endUtc) in available)
        {
            var booking = new Booking
            {
                Id = Guid.CreateVersion7(),
                CourtId = court.Id,
                Area = request.Area,
                TeamId = team?.Id,
                BookedByUserId = user.UserId,
                SeriesId = series.Id,
                StartUtc = startUtc,
                EndUtc = endUtc,
                Status = status,
                Price = price,
                Notes = Clean(request.Notes),
                CreatedAt = now,
                UpdatedAt = now,
            };
            created.Add(booking);
        }

        // One transaction: if a concurrent booking grabbed any date, the whole series is rolled back (409).
        await unitOfWork.ExecuteSeriallyAsync(async opCt =>
        {
            // Same lock order and account check as a single private booking: the person, then the court.
            if (team is null && await LockActiveBookerAsync(user, opCt) is not (UserRole.Coach or UserRole.Admin))
            {
                throw new ForbiddenException();
            }
            await bookings.LockCourtsAsync([court.Id], opCt);
            bookings.AddSeries(series);
            created.ForEach(bookings.Add);
        }, ct);

        var createdDtos = new List<BookingDto>(created.Count);
        foreach (var booking in created)
        {
            createdDtos.Add(await ReloadDtoAsync(user, booking.Id, ct));
        }
        return new SeriesResultDto(series.Id, false, price, occurrenceDtos, createdDtos);
    }

    public async Task<BookingDto> UpdateAsync(CurrentUser user, Guid id, UpdateBookingRequest request, CancellationToken ct)
    {
        await updateValidator.EnsureValidAsync(request, ct);
        var now = clock.UtcNow;
        Booking? updated = null;
        await unitOfWork.ExecuteSeriallyAsync(async opCt => updated = await UpdateUnderLockAsync(user, id, request, now, opCt), ct);
        return updated!.ToDto(user, now, Tz);
    }

    /// <summary>
    /// One transaction: court locks, then the practice's row lock, then the writes. Whoever waited for the court sees the
    /// slot as taken here and gets alternatives; a change to this booking itself is caught by its version on save.
    /// </summary>
    private async Task<Booking> UpdateUnderLockAsync(CurrentUser user, Guid id, UpdateBookingRequest request, DateTimeOffset now, CancellationToken ct)
    {
        var booking = await LoadManageableAsync(user, id, ct);
        BookingMappings.EnsureMayChange(booking, user);
        await bookings.LockCourtsAsync([booking.CourtId, request.CourtId], ct);
        EnsureChangeable(booking, now);

        if (!BookingRules.IsMove(booking, request, Tz))
        {
            // Only the notes: the price snapshot, the status and the practice stay as they are.
            booking.Notes = Clean(request.Notes);
            booking.UpdatedAt = now;
            return booking;
        }

        var settings = await hallSettings.GetAsync(ct);
        if (!user.IsAdmin && BookingRules.IsLateCancellation(booking, now, settings.CancellationHours))
        {
            // Otherwise a coach could move a booking away instead of paying for a late cancellation (BR-07).
            throw new ConflictException(ServerText.MoveTooLate);
        }
        ThrowIfInvalid(BookingRules.ValidateWindow(request.StartLocal, request.DurationMinutes, settings, now, Tz));
        var court = booking.CourtId == request.CourtId ? booking.Court! : await GetActiveCourtAsync(request.CourtId, ct);
        if (!court.IsActive)
        {
            throw new ConflictException("This court is not active.");
        }
        EnsureAreaAllowed(court, request.Area);

        var (startUtc, endUtc) = ToUtcRange(request.StartLocal, request.DurationMinutes);
        await EnsureFreeAsync(court.Id, request.Area, startUtc, endUtc, booking.Id, settings, request.StartLocal, request.DurationMinutes, ct);

        var (oldTimes, courtChanged) = ((booking.StartUtc, booking.EndUtc), booking.CourtId != court.Id);
        booking.CourtId = court.Id;
        booking.Court = court;
        booking.Area = request.Area;
        booking.StartUtc = startUtc;
        booking.EndUtc = endUtc;
        booking.Price = BookingRules.CalculatePrice(court, settings, request.StartLocal, request.DurationMinutes, request.Area);
        booking.Notes = Clean(request.Notes);
        booking.UpdatedAt = now;
        if (booking.Status == BookingStatus.Confirmed)
        {
            // The approval was for the old slot, so the new one goes through the same rule as a new booking.
            booking.Status = InitialStatus(user, settings);
        }
        await MoveLinkedEventsAsync(booking, oldTimes, courtChanged ? court.Name : null, ct);
        return booking;
    }

    /// <summary>
    /// The practice follows its booking (see <see cref="BookingRules.MovePractice"/>). When the practice's own start
    /// changes, its answers are deleted, because "going on Monday" says nothing about Thursday. A cancelled event is left
    /// alone, and so is the location while the court stays the same.
    /// </summary>
    private async Task MoveLinkedEventsAsync(
        Booking booking, (DateTimeOffset StartUtc, DateTimeOffset EndUtc) oldTimes, string? newCourtName, CancellationToken ct)
    {
        foreach (var linked in (await teamEvents.ListByBookingForUpdateAsync(booking.Id, ct)).Where(e => !e.IsCancelled))
        {
            var (startUtc, endUtc) = BookingRules.MovePractice((linked.StartUtc, linked.EndUtc), oldTimes, (booking.StartUtc, booking.EndUtc));
            if (linked.StartUtc != startUtc)
            {
                linked.Rsvps.Clear();
            }
            linked.StartUtc = startUtc;
            linked.EndUtc = endUtc;
            linked.Location = newCourtName ?? linked.Location;
        }
    }

    public async Task<BookingDto> CancelAsync(CurrentUser user, Guid id, CancelBookingRequest request, CancellationToken ct)
    {
        await cancelValidator.EnsureValidAsync(request, ct);
        var booking = await LoadManageableAsync(user, id, ct);
        BookingMappings.EnsureMayChange(booking, user);
        var now = clock.UtcNow;
        if (!booking.IsActive)
        {
            throw new ConflictException("This booking is already cancelled or completed.");
        }
        if (booking.StartUtc <= now && !user.IsAdmin)
        {
            throw new ConflictException("A booking that has started can only be cancelled by the hall manager.");
        }

        var settings = await hallSettings.GetAsync(ct);
        booking.Cancel(Clean(request.Reason), BookingRules.IsLateCancellation(booking, now, settings.CancellationHours), now);
        await CancelLinkedEventsAsync(booking.Id, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return booking.ToDto(user, now, Tz);
    }

    /// <summary>No court, no practice: events created from this booking are cancelled with it.</summary>
    private async Task CancelLinkedEventsAsync(Guid bookingId, CancellationToken ct)
    {
        foreach (var linked in await teamEvents.ListByBookingAsync(bookingId, ct))
        {
            linked.IsCancelled = true;
        }
    }

    public async Task<BookingDto> ApproveAsync(CurrentUser user, Guid id, uint? version, CancellationToken ct)
    {
        var booking = await LoadPendingForAdminAsync(user, id, version, ct);
        var now = clock.UtcNow;
        booking.Status = BookingStatus.Confirmed;
        booking.UpdatedAt = now;
        await unitOfWork.SaveChangesAsync(ct);
        return booking.ToDto(user, now, Tz);
    }

    public async Task<BookingDto> RejectAsync(CurrentUser user, Guid id, CancelBookingRequest request, CancellationToken ct)
    {
        await cancelValidator.EnsureValidAsync(request, ct);
        var booking = await LoadPendingForAdminAsync(user, id, null, ct);
        if (booking.Payments.Count > 0)
        {
            // A rejected booking is in no payment screen, so the money would disappear. It got here by moving a paid booking.
            throw new ConflictException(ServerText.RejectHasPayments);
        }
        var now = clock.UtcNow;
        booking.Status = BookingStatus.Cancelled;
        booking.CancellationReason = Clean(request.Reason);
        booking.CancelledAt = now;
        booking.UpdatedAt = now;
        await CancelLinkedEventsAsync(booking.Id, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return booking.ToDto(user, now, Tz);
    }

    private async Task<Booking> LoadPendingForAdminAsync(CurrentUser user, Guid id, uint? version, CancellationToken ct)
    {
        if (!user.IsAdmin)
        {
            throw new ForbiddenException();
        }
        var booking = await bookings.GetByIdAsync(id, ct) ?? throw new NotFoundException(nameof(Booking), id);
        BookingMappings.EnsureMayChange(booking, user);
        if (version is { } seen && seen != booking.Version)
        {
            throw new ConflictException(ServerText.BookingChanged);
        }
        if (booking.Status != BookingStatus.Pending)
        {
            throw new ConflictException("Only pending bookings can be approved or rejected.");
        }
        return booking;
    }

    /// <summary>
    /// Returns 404 (not 403) for bookings the caller may not see, so the endpoint does not confirm which ids exist.
    /// </summary>
    private async Task<Booking> LoadManageableAsync(CurrentUser user, Guid id, CancellationToken ct)
    {
        var booking = await bookings.GetByIdAsync(id, ct);
        if (booking is null || !BookingMappings.CanManage(booking, user))
        {
            throw new NotFoundException(nameof(Booking), id);
        }
        return booking;
    }

    private static void EnsureChangeable(Booking booking, DateTimeOffset now)
    {
        if (!booking.IsActive)
        {
            throw new ConflictException("Cancelled or completed bookings cannot be changed.");
        }
        if (booking.StartUtc <= now)
        {
            throw new ConflictException("A booking that has started cannot be moved.");
        }
    }

    private async Task<Court> GetActiveCourtAsync(Guid courtId, CancellationToken ct)
    {
        var court = await courts.GetByIdAsync(courtId, ct);
        if (court is null || !court.IsActive)
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["courtId"] = [ServerText.Localize("Court not found or inactive.")] });
        }
        return court;
    }

    /// <summary>BR-05: a coach may book only for teams they coach; admins for any active team; a player for none.</summary>
    private async Task<Team> GetTeamForAsync(CurrentUser user, Guid teamId, CancellationToken ct)
    {
        var team = await teams.GetByIdAsync(teamId, ct);
        if (team is null || !team.IsActive || !user.CanManage(team))
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["teamId"] = [ServerText.Localize("Team not found or not yours.")] });
        }
        return team;
    }

    /// <summary>A half can be booked only on a court that can be split (a half court is booked whole).</summary>
    private static void EnsureAreaAllowed(Court court, CourtArea area)
    {
        if (area.IsHalf() && !court.AllowsHalfBooking)
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["area"] = [ServerText.Localize("This court can only be booked as a whole.")] });
        }
    }

    /// <summary>Busy ranges on the court that collide with the requested area (a half does not collide with the other half).</summary>
    private async Task<IReadOnlyList<BusyRangeDto>> GetClashesAsync(
        Guid courtId, CourtArea area, DateTimeOffset startUtc, DateTimeOffset endUtc, Guid? excludeBookingId, CancellationToken ct)
    {
        var busy = await bookings.GetBusyRangesAsync([courtId], startUtc, endUtc, excludeBookingId, ct);
        return [.. busy.Where(b => BookingRules.Clashes(b, courtId, area, startUtc, endUtc))];
    }

    /// <summary>
    /// Friendly pre-check that returns the clashing ranges and concrete alternatives. It is not the guarantee:
    /// a series does not wait for the court before checking, and then the exclusion constraint rejects the second writer.
    /// </summary>
    private async Task EnsureFreeAsync(
        Guid courtId, CourtArea area, DateTimeOffset startUtc, DateTimeOffset endUtc, Guid? excludeBookingId,
        HallSettings settings, DateTime startLocal, int durationMinutes, CancellationToken ct)
    {
        var clashes = await GetClashesAsync(courtId, area, startUtc, endUtc, excludeBookingId, ct);
        if (clashes.Count == 0)
        {
            return;
        }

        var alternatives = await FindAlternativesAsync(courtId, area, startLocal, durationMinutes, excludeBookingId, settings, ct);
        throw new BookingConflictException(clashes, alternatives);
    }

    /// <summary>
    /// Alternatives in order of "least change for the team": the other half of the same court at the same time (for a half),
    /// then the same time on another court, then the nearest free start on the same court that day.
    /// </summary>
    private async Task<IReadOnlyList<BookingAlternativeDto>> FindAlternativesAsync(
        Guid courtId, CourtArea area, DateTime startLocal, int durationMinutes, Guid? excludeBookingId, HallSettings settings, CancellationToken ct)
    {
        var activeCourts = await courts.ListAsync(includeInactive: false, ct);
        var day = DateOnly.FromDateTime(startLocal);
        var (dayStartUtc, _) = ToUtcRange(day.ToDateTime(settings.OpenTime), 0);
        var (_, dayEndUtc) = ToUtcRange(day.ToDateTime(settings.CloseTime), 0);
        var busy = await bookings.GetBusyRangesAsync([.. activeCourts.Select(c => c.Id)], dayStartUtc, dayEndUtc, excludeBookingId, ct);
        var now = clock.UtcNow;

        bool IsFree(Guid court, CourtArea candidateArea, DateTime candidateLocal)
        {
            if (BookingRules.ValidateWindow(candidateLocal, durationMinutes, settings, now, Tz).Count > 0)
            {
                return false;
            }
            var (s, e) = ToUtcRange(candidateLocal, durationMinutes);
            return !busy.Any(b => BookingRules.Clashes(b, court, candidateArea, s, e));
        }

        var result = new List<BookingAlternativeDto>();
        var sameCourt = activeCourts.FirstOrDefault(c => c.Id == courtId);
        void Offer(Court court, CourtArea offeredArea, DateTime offeredStart) =>
            result.Add(new BookingAlternativeDto(court.Id, court.Name, offeredStart, offeredStart.AddMinutes(durationMinutes), offeredArea));

        if (sameCourt is not null && area.IsHalf() && IsFree(courtId, area.Other(), startLocal))
        {
            Offer(sameCourt, area.Other(), startLocal);
        }

        foreach (var other in activeCourts.Where(c => c.Id != courtId))
        {
            if (result.Count >= MaxAlternatives - 1)
            {
                break;
            }
            // A half request may move to a half (or, on a court that cannot be split, the whole small court) elsewhere.
            var candidates = area.IsHalf() && other.AllowsHalfBooking ? new[] { CourtArea.HalfA, CourtArea.HalfB } : [area.IsHalf() ? CourtArea.Full : area];
            var free = candidates.Where(a => IsFree(other.Id, a, startLocal)).Cast<CourtArea?>().FirstOrDefault();
            if (free is { } freeArea)
            {
                Offer(other, freeArea, startLocal);
            }
        }

        if (sameCourt is not null)
        {
            // Walk outward from the requested start: +1 slot, -1 slot, +2, -2 ... so the nearest free time wins.
            var maxSteps = (int)((settings.CloseTime - settings.OpenTime).TotalMinutes / settings.SlotMinutes);
            for (var step = 1; step <= maxSteps && result.Count < MaxAlternatives; step++)
            {
                foreach (var candidate in new[] { startLocal.AddMinutes(step * settings.SlotMinutes), startLocal.AddMinutes(-step * settings.SlotMinutes) })
                {
                    if (result.Count < MaxAlternatives && DateOnly.FromDateTime(candidate) == day && IsFree(courtId, area, candidate))
                    {
                        Offer(sameCourt, area, candidate);
                        break;
                    }
                }
                if (result.Any(r => r.CourtId == courtId && r.StartLocal != startLocal))
                {
                    break;
                }
            }
        }

        return result;
    }

    private async Task<BookingDto> ReloadDtoAsync(CurrentUser user, Guid id, CancellationToken ct)
    {
        var booking = await bookings.GetByIdAsync(id, ct) ?? throw new NotFoundException(nameof(Booking), id);
        return booking.ToDto(user, clock.UtcNow, Tz);
    }

    private (DateTimeOffset StartUtc, DateTimeOffset EndUtc) ToUtcRange(DateTime startLocal, int durationMinutes)
    {
        var startUtc = BookingRules.TryToUtc(startLocal, Tz)
            ?? throw new RequestValidationException(new Dictionary<string, string[]> { ["startLocal"] = [ServerText.Localize("This local time does not exist.")] });
        var endUtc = BookingRules.TryToUtc(startLocal.AddMinutes(durationMinutes), Tz) ?? startUtc.AddMinutes(durationMinutes);
        return (startUtc, endUtc);
    }

    private static BookingStatus InitialStatus(CurrentUser user, HallSettings settings) =>
        settings.RequiresApproval && !user.IsAdmin ? BookingStatus.Pending : BookingStatus.Confirmed;

    private static IEnumerable<DateOnly> EnumerateDates(DateOnly from, DateOnly to, DayOfWeek dayOfWeek)
    {
        var first = from.AddDays(((int)dayOfWeek - (int)from.DayOfWeek + 7) % 7);
        for (var date = first; date <= to; date = date.AddDays(7))
        {
            yield return date;
        }
    }

    private static void ThrowIfInvalid(Dictionary<string, string[]> errors)
    {
        if (errors.Count > 0)
        {
            throw new RequestValidationException(errors);
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
