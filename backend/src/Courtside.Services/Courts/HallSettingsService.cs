using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Courts;

public interface IHallSettingsService
{
    Task<HallSettingsDto> GetAsync(CancellationToken ct);
    Task<HallSettingsDto> UpdateAsync(UpdateHallSettingsRequest request, CancellationToken ct);
}

internal sealed class HallSettingsService(
    IHallSettingsRepository settings,
    IUnitOfWork unitOfWork,
    IValidator<UpdateHallSettingsRequest> validator,
    IClock clock) : IHallSettingsService
{
    public async Task<HallSettingsDto> GetAsync(CancellationToken ct) => ToDto(await settings.GetAsync(ct));

    public async Task<HallSettingsDto> UpdateAsync(UpdateHallSettingsRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var entity = await settings.GetAsync(ct);
        entity.Name = request.Name.Trim();
        entity.OpenTime = request.OpenTime;
        entity.CloseTime = request.CloseTime;
        entity.SlotMinutes = request.SlotMinutes;
        entity.MinBookingMinutes = request.MinBookingMinutes;
        entity.CancellationHours = request.CancellationHours;
        entity.RequiresApproval = request.RequiresApproval;
        entity.PeakStart = request.PeakStart;
        entity.PeakEnd = request.PeakEnd;
        entity.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        entity.UpdatedAt = clock.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);
        return ToDto(entity);
    }

    private static HallSettingsDto ToDto(HallSettings s) =>
        new(s.Name, s.TimeZoneId, s.OpenTime, s.CloseTime, s.SlotMinutes, s.MinBookingMinutes, s.CancellationHours, s.RequiresApproval, s.PeakStart, s.PeakEnd, s.Address);
}

internal sealed class UpdateHallSettingsRequestValidator : AbstractValidator<UpdateHallSettingsRequest>
{
    private static readonly int[] AllowedSlotMinutes = [15, 30, 60];

    public UpdateHallSettingsRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(100);
        RuleFor(r => r.Address).MaximumLength(200);
        RuleFor(r => r.CloseTime).GreaterThan(r => r.OpenTime).WithMessage(_ => ServerText.Localize("Closing time must be after opening time."));
        RuleFor(r => r.SlotMinutes).Must(m => AllowedSlotMinutes.Contains(m)).WithMessage(_ => ServerText.Localize("Slot must be 15, 30 or 60 minutes."));
        RuleFor(r => r.MinBookingMinutes)
            .GreaterThanOrEqualTo(r => r.SlotMinutes)
            .Must((r, m) => r.SlotMinutes > 0 && m % r.SlotMinutes == 0).WithMessage(_ => ServerText.Localize("Minimum booking must be a multiple of the slot length."))
            .LessThanOrEqualTo(600);
        RuleFor(r => r.CancellationHours).InclusiveBetween(0, 168);
        RuleFor(r => r.PeakEnd)
            .NotNull().GreaterThan(r => r.PeakStart).WithMessage(_ => ServerText.Localize("Peak end must be after peak start."))
            .When(r => r.PeakStart.HasValue);
    }
}
