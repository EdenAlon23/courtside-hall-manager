using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Abstractions.Security;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Bookings;
using Courtside.Services.Teams;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Privacy;

/// <summary>Data-subject rights for a signed-in user: see everything we hold (access) and erase it (deletion).</summary>
public interface IPrivacyService
{
    Task<MyDataExportDto> ExportMyDataAsync(Guid userId, CancellationToken ct);

    /// <summary>Anonymizes the account, cancels its upcoming private bookings, deletes the player card it owns and every session. Asks for the password again.</summary>
    Task DeleteMyAccountAsync(Guid userId, DeleteAccountRequest request, CancellationToken ct);
}

internal sealed class PrivacyService(
    IUserRepository users,
    IPlayerRepository players,
    IPrivacyRepository privacy,
    ITeamRepository teams,
    IBookingRepository bookings,
    IHallSettingsRepository hallSettings,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IValidator<DeleteAccountRequest> deleteValidator,
    IAuditTrail audit,
    IClock clock) : IPrivacyService
{
    public async Task<MyDataExportDto> ExportMyDataAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException(nameof(User), userId);
        var export = await privacy.BuildExportAsync(user, clock.UtcNow, ct);
        await audit.RecordNowAsync(AuditActions.DataExported, nameof(User), user.Id.ToString(), ct, userId: user.Id);
        if (!user.IsSharedDemo)
        {
            return export;
        }
        var card = await players.GetByUserIdAsync(user.Id, ct);
        var isHidden = card is null || new CurrentUser(user.Id, user.Role, IsSharedDemo: true).IsContactHidden(card);
        return isHidden ? export with { PlayerCards = [.. export.PlayerCards.Select(WithoutContact)] } : export;
    }

    /// <summary>The same as a roster entry with hidden contact details.</summary>
    private static ExportPlayerCardDto WithoutContact(ExportPlayerCardDto card) =>
        card with { Phone = PhoneNumbers.Mask(card.Phone)!, Email = null, BirthDate = null, GuardianName = null, GuardianPhone = null };

    public async Task DeleteMyAccountAsync(Guid userId, DeleteAccountRequest request, CancellationToken ct)
    {
        await deleteValidator.EnsureValidAsync(request, ct);
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException(nameof(User), userId);
        if (user.IsSharedDemo)
        {
            throw new ForbiddenException(ServerText.Localize(ServerText.DemoReadOnly));
        }

        var now = clock.UtcNow;
        if (user.IsLockedOut(now))
        {
            throw new AccountLockedException(user.LockoutEndUtc!.Value);
        }
        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            // Counts toward the lockout like a failed login, so a stolen session can't guess its way to deletion.
            user.RegisterFailedLogin(now);
            audit.Record(AuditActions.LoginFailed, nameof(User), user.Id.ToString(), new { reason = "wrong-password-on-delete" }, user.Id);
            await unitOfWork.SaveChangesAsync(ct);
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["password"] = [ServerText.Localize(ServerText.WrongPassword)],
            });
        }

        await unitOfWork.ExecuteSeriallyAsync(opCt => EraseAccountAsync(userId, now, opCt), ct);
    }

    /// <summary>The checks and the deletion in one transaction, so nothing can change between them.</summary>
    private async Task EraseAccountAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        await users.LockAdminChangesAsync(ct);
        if (await users.GetByIdForUpdateAsync(userId, ct) is not { DeletedAt: null } user)
        {
            throw new NotFoundException(nameof(User), userId); // a second click: the first one already deleted it
        }

        // The hall must keep working: teams need a coach and the hall needs an admin.
        if (await teams.AnyActiveForCoachAsync(user.Id, ct))
        {
            throw new ConflictException(ServerText.Localize(ServerText.StillCoaching));
        }
        if (user.Role == UserRole.Admin && !await users.AnyOtherHallAdminAsync(user.Id, ct))
        {
            throw new ConflictException(ServerText.Localize(ServerText.LastAdmin));
        }

        // The user's own player card: deleted when it is on no team; otherwise it is the coach's roster entry, so it is
        // only unlinked from the account (the coach can remove it, which deletes it).
        if (await players.GetByUserIdAsync(user.Id, ct) is { } card)
        {
            if (card.Memberships.Count == 0)
            {
                await players.RemoveWithHistoryAsync(card, ct);
            }
            else
            {
                card.UserId = null;
                card.UpdatedAt = now;
            }
        }

        // An account that no longer exists must not hold a court. Only private bookings: a team's belong to the team.
        // Their free text goes from all of them, the past ones included.
        await privacy.ClearPrivateBookingTextAsync(user.Id, now, ct);
        var settings = await hallSettings.GetAsync(ct);
        foreach (var booking in await bookings.ListUpcomingPrivateForUpdateAsync(user.Id, now, ct))
        {
            booking.Cancel(reason: null, BookingRules.IsLateCancellation(booking, now, settings.CancellationHours), now);
        }

        // Bookings and payments stay (7-year accounting records) but now point to an anonymous row.
        audit.Record(AuditActions.AccountDeleted, nameof(User), user.Id.ToString(), userId: user.Id);
        user.Anonymize(passwordHasher.Hash(Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")), now);
        await privacy.DeleteUserTracesAsync(user.Id, ct);
    }
}
