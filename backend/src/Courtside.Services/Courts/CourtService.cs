using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Exceptions;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Courts;

public interface ICourtService
{
    Task<IReadOnlyList<CourtDto>> ListAsync(bool includeInactive, CancellationToken ct);
    Task<CourtDto> GetAsync(Guid id, CancellationToken ct);
    Task<CourtDto> CreateAsync(UpsertCourtRequest request, CancellationToken ct);
    Task<CourtDto> UpdateAsync(Guid id, UpsertCourtRequest request, CancellationToken ct);
    Task DeleteAsync(Guid id, CancellationToken ct);
}

internal sealed class CourtService(
    ICourtRepository courts,
    IBookingRepository bookings,
    IUnitOfWork unitOfWork,
    IValidator<UpsertCourtRequest> validator,
    IClock clock) : ICourtService
{
    public async Task<IReadOnlyList<CourtDto>> ListAsync(bool includeInactive, CancellationToken ct) =>
        [.. (await courts.ListAsync(includeInactive, ct)).Select(ToDto)];

    public async Task<CourtDto> GetAsync(Guid id, CancellationToken ct) =>
        ToDto(await courts.GetByIdAsync(id, ct) ?? throw new NotFoundException(nameof(Court), id));

    public async Task<CourtDto> CreateAsync(UpsertCourtRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        await EnsureUniqueNameAsync(request.Name, null, ct);

        var now = clock.UtcNow;
        var court = new Court { Id = Guid.CreateVersion7(), Name = request.Name.Trim(), CreatedAt = now };
        Apply(court, request, now);
        courts.Add(court);
        await unitOfWork.SaveChangesAsync(ct);
        return ToDto(court);
    }

    public async Task<CourtDto> UpdateAsync(Guid id, UpsertCourtRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var court = await courts.GetByIdAsync(id, ct) ?? throw new NotFoundException(nameof(Court), id);
        await EnsureUniqueNameAsync(request.Name, id, ct);
        if (court.AllowsHalfBooking && !request.AllowsHalfBooking
            && await bookings.AnyUpcomingHalfBookingsAsync(id, clock.UtcNow, ct))
        {
            // Turning halves off would leave half bookings on a court that no longer has halves (hall map, pricing).
            throw new ConflictException(ServerText.Localize(ServerText.HalvesInUse));
        }

        Apply(court, request, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(ct);
        return ToDto(court);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var court = await courts.GetByIdAsync(id, ct) ?? throw new NotFoundException(nameof(Court), id);
        if (await bookings.AnyForCourtAsync(id, ct))
        {
            // Bookings are financial records, so a court with history is deactivated instead of deleted.
            throw new ConflictException("This court has bookings. Deactivate it instead of deleting it.");
        }
        courts.Remove(court);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task EnsureUniqueNameAsync(string name, Guid? excludeId, CancellationToken ct)
    {
        if (await courts.NameExistsAsync(name.Trim(), excludeId, ct))
        {
            throw new ConflictException("A court with this name already exists.");
        }
    }

    private static void Apply(Court court, UpsertCourtRequest request, DateTimeOffset now)
    {
        court.Name = request.Name.Trim();
        court.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        court.HourlyRate = request.HourlyRate;
        court.PeakHourlyRate = request.PeakHourlyRate;
        court.IsActive = request.IsActive;
        court.SortOrder = request.SortOrder;
        court.AllowsHalfBooking = request.AllowsHalfBooking;
        court.UpdatedAt = now;
    }

    private static CourtDto ToDto(Court c) =>
        new(c.Id, c.Name, c.Description, c.HourlyRate, c.PeakHourlyRate, c.IsActive, c.SortOrder, c.AllowsHalfBooking);
}

internal sealed class UpsertCourtRequestValidator : AbstractValidator<UpsertCourtRequest>
{
    public UpsertCourtRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(60);
        RuleFor(r => r.Description).MaximumLength(300);
        RuleFor(r => r.HourlyRate).GreaterThan(0).LessThanOrEqualTo(10_000).PrecisionScale(10, 2, true);
        RuleFor(r => r.PeakHourlyRate)
            .GreaterThanOrEqualTo(r => r.HourlyRate).WithMessage(_ => ServerText.Localize("Peak rate must be at least the regular rate."))
            .LessThanOrEqualTo(10_000)
            .When(r => r.PeakHourlyRate.HasValue);
        RuleFor(r => r.SortOrder).InclusiveBetween(0, 1000);
    }
}
