using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Bookings;

public interface IPaymentService
{
    Task<PaymentDto> RecordAsync(CurrentUser user, Guid bookingId, RecordPaymentRequest request, CancellationToken ct);
    Task<OutstandingPaymentsReportDto> GetOutstandingAsync(CurrentUser user, CancellationToken ct);
}

/// <summary>
/// Payments are recorded manually by the hall manager (cash, transfer, Bit, card at the desk); there is no payment gateway in the MVP.
/// A late cancellation (BR-07) stays chargeable, so it appears in the outstanding report.
/// </summary>
internal sealed class PaymentService(
    IBookingRepository bookings,
    IUnitOfWork unitOfWork,
    IClock clock,
    IValidator<RecordPaymentRequest> validator) : IPaymentService
{
    public async Task<PaymentDto> RecordAsync(CurrentUser user, Guid bookingId, RecordPaymentRequest request, CancellationToken ct)
    {
        if (!user.IsAdmin)
        {
            throw new ForbiddenException();
        }
        await validator.EnsureValidAsync(request, ct);

        var booking = await bookings.GetByIdAsync(bookingId, ct) ?? throw new NotFoundException(nameof(Booking), bookingId);
        BookingMappings.EnsureMayChange(booking, user);
        if (booking.Status is BookingStatus.Cancelled && !booking.IsLateCancellation)
        {
            throw new ConflictException("This booking was cancelled in time and has nothing to pay.");
        }

        if (booking.Status is BookingStatus.Pending)
        {
            // A rejected request drops out of every payment screen, so money taken before approval would get lost.
            throw new ConflictException("Approve this booking before recording a payment.");
        }

        var outstanding = booking.Price - booking.Payments.Sum(p => p.Amount);
        if (request.Amount > outstanding)
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["amount"] = [ServerText.Localize("Amount exceeds the outstanding balance ({0:0.00}).", outstanding)],
            });
        }

        var payment = new Payment
        {
            Id = Guid.CreateVersion7(),
            BookingId = booking.Id,
            Amount = request.Amount,
            Method = request.Method,
            PaidAt = clock.UtcNow,
            RecordedByUserId = user.UserId,
            Reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim(),
        };
        bookings.AddPayment(payment);
        // Touch the booking so its xmin changes: two admins recording payments at once cannot both pass the balance check.
        booking.UpdatedAt = payment.PaidAt;
        await unitOfWork.SaveChangesAsync(ct);
        return payment.ToDto();
    }

    public async Task<OutstandingPaymentsReportDto> GetOutstandingAsync(CurrentUser user, CancellationToken ct)
    {
        var rows = (await bookings.ListWithOutstandingBalanceAsync(ct))
            .Select(b =>
            {
                var paid = b.Payments.Sum(p => p.Amount);
                return new OutstandingPaymentRowDto(
                    b.Id,
                    b.Court?.Name ?? string.Empty,
                    b.Team?.Name,
                    BookingMappings.BookerNameFor(b, user),
                    BookingRules.ToLocal(b.StartUtc, clock.HallTimeZone),
                    b.Status,
                    b.IsLateCancellation,
                    b.Price,
                    paid,
                    b.Price - paid);
            })
            .ToList();
        return new OutstandingPaymentsReportDto(rows, rows.Sum(r => r.Outstanding));
    }
}
