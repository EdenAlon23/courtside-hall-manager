using Courtside.Api.Infrastructure.Auth;
using Courtside.Core.Dtos;
using Courtside.Services.Bookings;
using Courtside.Services.Reports;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Controllers;

/// <summary>Court bookings. Ownership (BR-05) is enforced in the service; the attributes only gate by role.</summary>
[ApiController]
[Route("api/v1/bookings")]
[Authorize]
public sealed class BookingsController(IBookingService bookingService, IPaymentService paymentService) : ControllerBase
{
    /// <summary>Bookings in a UTC range (default: from yesterday, 7 days). Admin sees all; a coach sees their own and their teams'; a player only their own.</summary>
    [HttpGet]
    public Task<IReadOnlyList<BookingDto>> List(
        [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] Guid? courtId, [FromQuery] Guid? teamId, CancellationToken ct) =>
        bookingService.ListAsync(User.ToCurrentUser(), from, to, courtId, teamId, ct);

    [HttpGet("{id:guid}")]
    public Task<BookingDetailsDto> Get(Guid id, CancellationToken ct) => bookingService.GetAsync(User.ToCurrentUser(), id, ct);

    /// <summary>Creates a booking. 409 with conflicts and alternatives when the slot is taken; a plain 409 at a player's booking limit.</summary>
    [HttpPost]
    [ProducesResponseType<BookingDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingDto>> Create(CreateBookingRequest request, CancellationToken ct)
    {
        var booking = await bookingService.CreateAsync(User.ToCurrentUser(), request, ct);
        return CreatedAtAction(nameof(Get), new { id = booking.Id }, booking);
    }

    /// <summary>The price, initial status and availability of a booking, with the same checks as creating it. Saves nothing.</summary>
    [HttpPost("preview")]
    [ProducesResponseType<BookingPreviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<BookingPreviewDto> Preview(CreateBookingRequest request, CancellationToken ct) =>
        bookingService.PreviewAsync(User.ToCurrentUser(), request, ct);

    /// <summary>Weekly series. With dryRun=true nothing is saved and every date is returned as Available/Conflict/Past.</summary>
    [HttpPost("series")]
    [Authorize(Policy = Policies.CoachOrAdmin)]
    public Task<SeriesResultDto> CreateSeries(CreateSeriesRequest request, [FromQuery] bool dryRun = false, CancellationToken ct = default) =>
        bookingService.CreateSeriesAsync(User.ToCurrentUser(), request, dryRun, ct);

    /// <summary>Moves a booking (court, time or length) and recalculates its price.</summary>
    [HttpPatch("{id:guid}")]
    public Task<BookingDto> Update(Guid id, UpdateBookingRequest request, CancellationToken ct) =>
        bookingService.UpdateAsync(User.ToCurrentUser(), id, request, ct);

    [HttpPost("{id:guid}/cancel")]
    public Task<BookingDto> Cancel(Guid id, CancelBookingRequest request, CancellationToken ct) =>
        bookingService.CancelAsync(User.ToCurrentUser(), id, request, ct);

    /// <summary>Approves a pending booking. With <paramref name="version"/> (from the booking), 409 when it changed since.</summary>
    [HttpPost("{id:guid}/approve")]
    [Authorize(Policy = Policies.Admin)]
    public Task<BookingDto> Approve(Guid id, [FromQuery] uint? version, CancellationToken ct) =>
        bookingService.ApproveAsync(User.ToCurrentUser(), id, version, ct);

    [HttpPost("{id:guid}/reject")]
    [Authorize(Policy = Policies.Admin)]
    public Task<BookingDto> Reject(Guid id, CancelBookingRequest request, CancellationToken ct) =>
        bookingService.RejectAsync(User.ToCurrentUser(), id, request, ct);

    [HttpPost("{id:guid}/payments")]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PaymentDto>> RecordPayment(Guid id, RecordPaymentRequest request, CancellationToken ct)
    {
        var payment = await paymentService.RecordAsync(User.ToCurrentUser(), id, request, ct);
        return CreatedAtAction(nameof(Get), new { id }, payment);
    }
}

[ApiController]
[Route("api/v1/availability")]
public sealed class AvailabilityController(IAvailabilityService availabilityService, IWeekAvailabilityService weekAvailabilityService) : ControllerBase
{
    /// <summary>Free/taken slots for one hall-local date. Public and anonymous: no booking details are exposed.</summary>
    [HttpGet]
    [AllowAnonymous]
    public Task<AvailabilityDto> Get([FromQuery] DateOnly date, [FromQuery] Guid? courtId, CancellationToken ct) =>
        availabilityService.GetAsync(date, courtId, ct);

    /// <summary>Week view (B2/D1) of one court: a day/hour grid of Free/Taken/Partial/Unavailable, no booking details.</summary>
    [HttpGet("week")]
    [AllowAnonymous]
    [ProducesResponseType<WeekAvailabilityDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<WeekAvailabilityDto> GetWeek([FromQuery] DateOnly start, [FromQuery] Guid? courtId, CancellationToken ct) =>
        weekAvailabilityService.GetAsync(start, courtId, ct);
}

[ApiController]
[Route("api/v1/reports")]
[Authorize(Policy = Policies.Admin)]
public sealed class ReportsController(IPaymentService paymentService, IUtilizationReportService utilizationReportService) : ControllerBase
{
    /// <summary>Bookings whose price is not fully paid (including late cancellations).</summary>
    [HttpGet("outstanding-payments")]
    public Task<OutstandingPaymentsReportDto> OutstandingPayments(CancellationToken ct) =>
        paymentService.GetOutstandingAsync(User.ToCurrentUser(), ct);

    /// <summary>B8: booked vs. available hours by court, weekday and hour, for a hall-local date range (at most 92 days).</summary>
    [HttpGet("utilization")]
    [ProducesResponseType<UtilizationReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<UtilizationReportDto> Utilization(
        [FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? courtId, CancellationToken ct) =>
        utilizationReportService.GetAsync(from, to, courtId, ct);
}
