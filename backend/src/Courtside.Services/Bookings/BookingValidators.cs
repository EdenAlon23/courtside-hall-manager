using Courtside.Core.Dtos;
using Courtside.Services.Time;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Bookings;

// Shape validation only. Rules that need hall settings or the database (hours, overlap, ownership) live in BookingService/BookingRules.
internal sealed class CreateBookingRequestValidator : AbstractValidator<CreateBookingRequest>
{
    public CreateBookingRequestValidator()
    {
        RuleFor(r => r.CourtId).NotEmpty();
        RuleFor(r => r.TeamId).NotEqual(Guid.Empty).When(r => r.TeamId.HasValue);
        RuleFor(r => r.DurationMinutes).InclusiveBetween(15, BookingRules.MaxBookingMinutes);
        RuleFor(r => r.Notes).MaximumLength(500);
        RuleFor(r => r.Area).IsInEnum();
    }
}

internal sealed class UpdateBookingRequestValidator : AbstractValidator<UpdateBookingRequest>
{
    public UpdateBookingRequestValidator()
    {
        RuleFor(r => r.CourtId).NotEmpty();
        RuleFor(r => r.DurationMinutes).InclusiveBetween(15, BookingRules.MaxBookingMinutes);
        RuleFor(r => r.Notes).MaximumLength(500);
        RuleFor(r => r.Area).IsInEnum();
    }
}

internal sealed class CancelBookingRequestValidator : AbstractValidator<CancelBookingRequest>
{
    public CancelBookingRequestValidator() => RuleFor(r => r.Reason).MaximumLength(300);
}

internal sealed class CreateSeriesRequestValidator : AbstractValidator<CreateSeriesRequest>
{
    public const int MaxSeriesDays = 26 * 7;

    public CreateSeriesRequestValidator()
    {
        RuleFor(r => r.CourtId).NotEmpty();
        RuleFor(r => r.TeamId).NotEqual(Guid.Empty).When(r => r.TeamId.HasValue);
        RuleFor(r => r.DayOfWeek).IsInEnum();
        RuleFor(r => r.Area).IsInEnum();
        RuleFor(r => r.DurationMinutes).InclusiveBetween(15, BookingRules.MaxBookingMinutes);
        RuleFor(r => r.FromDate).Must(d => SupportedDates.IsSupported(d.Year)).WithMessage(_ => ServerText.Localize(ServerText.DateOutOfRange));
        RuleFor(r => r.ToDate).Must(d => SupportedDates.IsSupported(d.Year)).WithMessage(_ => ServerText.Localize(ServerText.DateOutOfRange));
        RuleFor(r => r.ToDate).GreaterThanOrEqualTo(r => r.FromDate).WithMessage(_ => ServerText.Localize("End date must be on or after the start date."));
        RuleFor(r => r.ToDate)
            .Must((r, to) => to.DayNumber - r.FromDate.DayNumber <= MaxSeriesDays)
            .WithMessage(_ => ServerText.Localize("A series can span at most 26 weeks."));
        RuleFor(r => r.Notes).MaximumLength(500);
    }
}

internal sealed class RecordPaymentRequestValidator : AbstractValidator<RecordPaymentRequest>
{
    public RecordPaymentRequestValidator()
    {
        RuleFor(r => r.Amount).GreaterThan(0).LessThanOrEqualTo(100_000).PrecisionScale(10, 2, true);
        RuleFor(r => r.Method).IsInEnum();
        RuleFor(r => r.Reference).MaximumLength(100);
    }
}
