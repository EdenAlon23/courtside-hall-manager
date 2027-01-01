using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Teams;

public interface IRosterService
{
    Task<IReadOnlyList<RosterEntryDto>> GetRosterAsync(CurrentUser user, Guid teamId, CancellationToken ct);
    Task<RosterEntryDto> AddPlayerAsync(CurrentUser user, Guid teamId, AddPlayerToTeamRequest request, CancellationToken ct);
    Task<RosterEntryDto> UpdateMembershipAsync(CurrentUser user, Guid teamId, Guid playerId, UpdateMembershipRequest request, CancellationToken ct);
    Task RemovePlayerAsync(CurrentUser user, Guid teamId, Guid playerId, CancellationToken ct);
    Task<RosterEntryDto> UpdatePlayerAsync(CurrentUser user, Guid teamId, Guid playerId, UpdatePlayerRequest request, CancellationToken ct);
}

/// <summary>
/// Rosters hold phone numbers of minors and their parents, so only the team's coach and the hall admin can read or change them.
/// Everyone else gets 404, which does not reveal that the team or player exists.
/// </summary>
internal sealed class RosterService(
    ITeamRepository teams,
    IPlayerRepository players,
    ITeamEventRepository events,
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditTrail audit,
    IValidator<AddPlayerToTeamRequest> addValidator,
    IValidator<UpdatePlayerRequest> updateValidator) : IRosterService
{
    public async Task<IReadOnlyList<RosterEntryDto>> GetRosterAsync(CurrentUser user, Guid teamId, CancellationToken ct)
    {
        await GetManagedTeamAsync(user, teamId, ct);
        var roster = await players.GetRosterAsync(teamId, ct);
        // Reading the roster exposes phones, birth dates and guardian details, so the access itself is logged.
        await audit.RecordNowAsync(AuditActions.RosterViewed, nameof(Team), teamId.ToString(), ct, new { players = roster.Count });
        return [.. roster.Select(m => ToDto(user, m, m.Player!))];
    }

    public async Task<RosterEntryDto> AddPlayerAsync(CurrentUser user, Guid teamId, AddPlayerToTeamRequest request, CancellationToken ct)
    {
        await addValidator.EnsureValidAsync(request, ct);
        await GetManagedTeamAsync(user, teamId, ct);
        RosterEntryDto entry = null!;
        await unitOfWork.ExecuteSeriallyAsync(async opCt => entry = await AddPlayerUnderLockAsync(user, teamId, request, opCt), ct);
        return entry;
    }

    /// <summary>The checks and the insert under the team's lock: a double click's second request sees the first one's player.</summary>
    private async Task<RosterEntryDto> AddPlayerUnderLockAsync(CurrentUser user, Guid teamId, AddPlayerToTeamRequest request, CancellationToken ct)
    {
        await teams.LockAsync(teamId, ct);
        var team = await GetManagedTeamAsync(user, teamId, ct);
        var now = clock.UtcNow;

        Player player;
        if (request.PlayerId is { } existingId)
        {
            // C5: the same person on several teams is one record. A coach may only link players already on one of their teams.
            player = await players.GetByIdAsync(existingId, ct) ?? throw new NotFoundException(nameof(Player), existingId);
            if (!user.CanReach(player))
            {
                throw new NotFoundException(nameof(Player), existingId);
            }
            if (player.Memberships.Any(m => m.TeamId == teamId))
            {
                throw new ConflictException("The player is already on this team.");
            }
        }
        else
        {
            await EnsureNotOnTeamAsync(user, teamId, request.FullName!, PhoneNumbers.NormalizeIsraeli(request.Phone)!, ct);
            player = new Player
            {
                Id = Guid.CreateVersion7(),
                FullName = request.FullName!.Trim(),
                PhoneE164 = PhoneNumbers.NormalizeIsraeli(request.Phone)!,
                CreatedAt = now,
            };
            ApplyContactDetails(player, request.Email, request.BirthDate, request.GuardianName, request.GuardianPhone, request.ConsentMessaging, request.ConsentGivenBy, user.UserId, now);
            // The validator requires the coach's confirmation that the player (or guardian) was told about the data.
            player.PrivacyNoticeAt = now;
            players.Add(player);
        }

        await EnsureJerseyFreeAsync(teamId, request.JerseyNumber, player.Id, ct);
        var membership = new TeamMember
        {
            TeamId = team.Id,
            Team = team,
            PlayerId = player.Id,
            Player = player,
            JerseyNumber = request.JerseyNumber,
            Role = request.Role,
            JoinedAt = now,
        };
        players.AddMembership(membership);
        audit.Record(AuditActions.PlayerAdded, nameof(Player), player.Id.ToString(), new { teamId, existing = request.PlayerId is not null });
        return ToDto(user, membership, player);
    }

    public async Task<RosterEntryDto> UpdateMembershipAsync(
        CurrentUser user, Guid teamId, Guid playerId, UpdateMembershipRequest request, CancellationToken ct)
    {
        if (request.JerseyNumber is < 0 or > 99 || !Enum.IsDefined(request.Role))
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["jerseyNumber"] = ["Jersey number must be 0-99."] });
        }
        await GetManagedTeamAsync(user, teamId, ct);
        var membership = await players.GetMembershipAsync(teamId, playerId, ct) ?? throw new NotFoundException(nameof(Player), playerId);
        await EnsureJerseyFreeAsync(teamId, request.JerseyNumber, playerId, ct);

        membership.JerseyNumber = request.JerseyNumber;
        membership.Role = request.Role;
        await unitOfWork.SaveChangesAsync(ct);
        return await ReloadEntryAsync(user, teamId, playerId, ct);
    }

    public Task RemovePlayerAsync(CurrentUser user, Guid teamId, Guid playerId, CancellationToken ct) =>
        unitOfWork.ExecuteSeriallyAsync(opCt => RemovePlayerUnderLockAsync(user, teamId, playerId, opCt), ct);

    /// <summary>Under the team's lock a second click gets a clean 404. Answering takes the same event locks, so no answer slips in.</summary>
    private async Task RemovePlayerUnderLockAsync(CurrentUser user, Guid teamId, Guid playerId, CancellationToken ct)
    {
        await teams.LockAsync(teamId, ct);
        await GetManagedTeamAsync(user, teamId, ct);
        var membership = await players.GetMembershipAsync(teamId, playerId, ct) ?? throw new NotFoundException(nameof(Player), playerId);
        players.RemoveMembership(membership);
        // Otherwise the coach keeps counting someone who won't come to the next practice.
        await events.RemoveUpcomingAnswersAsync(teamId, playerId, clock.UtcNow, ct);

        // Off their last team and without an app account, nobody needs the card anymore: the phone, birth date and
        // guardian details are deleted for good, with the delivery history that copied the phone (data minimization).
        // A player with an account keeps the card; it is theirs, and goes when they delete the account.
        var player = await players.GetByIdAsync(playerId, ct);
        audit.Record(AuditActions.PlayerRemoved, nameof(Player), playerId.ToString(), new { teamId });
        if (player is { UserId: null } && player.Memberships.All(m => m.TeamId == teamId))
        {
            await players.RemoveWithHistoryAsync(player, ct);
            audit.Record(AuditActions.PlayerDeleted, nameof(Player), playerId.ToString(), new { reason = "removed-from-last-team" });
        }
    }

    public async Task<RosterEntryDto> UpdatePlayerAsync(CurrentUser user, Guid teamId, Guid playerId, UpdatePlayerRequest request, CancellationToken ct)
    {
        await updateValidator.EnsureValidAsync(request, ct);
        await GetManagedTeamAsync(user, teamId, ct);
        var player = await players.GetByIdAsync(playerId, ct);
        if (player is null || !player.Memberships.Any(m => m.TeamId == teamId))
        {
            throw new NotFoundException(nameof(Player), playerId);
        }
        if (user.IsCardLocked(player))
        {
            throw new ForbiddenException(ServerText.Localize(ServerText.DemoOthersPlayer));
        }

        var now = clock.UtcNow;
        player.FullName = request.FullName.Trim();
        player.PhoneE164 = PhoneNumbers.NormalizeIsraeli(request.Phone)!;
        ApplyContactDetails(player, request.Email, request.BirthDate, request.GuardianName, request.GuardianPhone, request.ConsentMessaging, request.ConsentGivenBy, user.UserId, now);
        audit.Record(AuditActions.PlayerUpdated, nameof(Player), playerId.ToString(), new { teamId, consent = request.ConsentMessaging });
        await unitOfWork.SaveChangesAsync(ct);
        return await ReloadEntryAsync(user, teamId, playerId, ct);
    }

    private async Task<Team> GetManagedTeamAsync(CurrentUser user, Guid teamId, CancellationToken ct)
    {
        var team = await teams.GetByIdAsync(teamId, ct);
        if (team is null || !user.CanManage(team))
        {
            throw new NotFoundException(nameof(Team), teamId);
        }
        return team;
    }

    private async Task EnsureJerseyFreeAsync(Guid teamId, short? jersey, Guid playerId, CancellationToken ct)
    {
        if (jersey is { } number && await players.JerseyTakenAsync(teamId, number, playerId, ct))
        {
            throw new ConflictException("This jersey number is already taken in the team.");
        }
    }

    /// <summary>
    /// The same rule as the file import: siblings may share a phone, but name and phone together are one person. A player
    /// whose phone the caller can't see is skipped, since "already on the team" would confirm a guessed number.
    /// </summary>
    private async Task EnsureNotOnTeamAsync(CurrentUser user, Guid teamId, string fullName, string phoneE164, CancellationToken ct)
    {
        var name = RosterImportParser.NormalizeName(fullName);
        var roster = await players.GetRosterAsync(teamId, ct);
        if (roster.Any(m => !user.IsContactHidden(m.Player!) && m.Player!.PhoneE164 == phoneE164 && RosterImportParser.NormalizeName(m.Player.FullName) == name))
        {
            throw new ConflictException(ServerText.Localize(ServerText.PlayerAlreadyOnTeam));
        }
    }

    private async Task<RosterEntryDto> ReloadEntryAsync(CurrentUser user, Guid teamId, Guid playerId, CancellationToken ct)
    {
        var entry = (await players.GetRosterAsync(teamId, ct)).Single(m => m.PlayerId == playerId);
        return ToDto(user, entry, entry.Player!);
    }

    internal static void ApplyContactDetails(
        Player player, string? email, DateOnly? birthDate, string? guardianName, string? guardianPhone, bool consent,
        ConsentGivenBy? consentGivenBy, Guid recordedBy, DateTimeOffset now)
    {
        player.Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        player.BirthDate = birthDate;
        player.GuardianName = string.IsNullOrWhiteSpace(guardianName) ? null : guardianName.Trim();
        player.GuardianPhoneE164 = PhoneNumbers.NormalizeIsraeli(guardianPhone);

        // Record when consent was given (proof under the anti-spam law); withdrawing it clears the timestamp.
        if (consent && !player.ConsentMessaging)
        {
            player.ConsentAt = now;
            player.ConsentRecordedByUserId = recordedBy;
        }
        else if (!consent)
        {
            player.ConsentAt = null;
            player.ConsentRecordedByUserId = null;
        }
        player.ConsentMessaging = consent;
        player.ConsentGivenBy = consent ? consentGivenBy ?? player.ConsentGivenBy ?? ConsentGivenBy.Player : null;
        player.UpdatedAt = now;
    }

    private static RosterEntryDto ToDto(CurrentUser user, TeamMember membership, Player p)
    {
        var isHidden = user.IsContactHidden(p);
        return new(
            p.Id,
            p.FullName,
            isHidden ? PhoneNumbers.Mask(p.PhoneE164)! : p.PhoneE164,
            isHidden ? null : p.Email,
            membership.JerseyNumber,
            membership.Role,
            p.ConsentMessaging,
            p.UserId.HasValue,
            isHidden ? null : p.GuardianName,
            isHidden ? null : p.GuardianPhoneE164,
            isHidden ? null : p.BirthDate,
            [.. p.Memberships
                .Where(m => m.TeamId != membership.TeamId && m.Team is { } other && (!user.IsSharedDemo || TeamAccess.IsDemoTeam(other)))
                .Select(m => m.Team!.Name)],
            p.ConsentGivenBy,
            isHidden);
    }
}

internal sealed class AddPlayerToTeamRequestValidator : AbstractValidator<AddPlayerToTeamRequest>
{
    public AddPlayerToTeamRequestValidator()
    {
        When(r => r.PlayerId is null, () =>
        {
            RuleFor(r => r.FullName).NotEmpty().MaximumLength(100);
            RuleFor(r => r.PrivacyNoticeGiven).Equal(true).WithMessage(_ => ServerText.Localize(ServerText.PlayerNoticeRequired));
            RuleFor(r => r.Phone).NotEmpty().Must(p => PhoneNumbers.NormalizeIsraeli(p) is not null).WithMessage(_ => ServerText.Localize("Enter a valid Israeli phone number."));
            RuleFor(r => r.Email).EmailAddress().MaximumLength(254).When(r => !string.IsNullOrWhiteSpace(r.Email));
            RuleFor(r => r.GuardianName).MaximumLength(100);
            RuleFor(r => r.GuardianPhone)
                .Must(p => PhoneNumbers.NormalizeIsraeli(p) is not null).WithMessage(_ => ServerText.Localize("Enter a valid Israeli phone number."))
                .When(r => !string.IsNullOrWhiteSpace(r.GuardianPhone));
            RuleFor(r => r.BirthDate).Must(BirthDates.IsPlausible).WithMessage(_ => ServerText.Localize(ServerText.BirthDateInFuture));
        });
        RuleFor(r => r.JerseyNumber).InclusiveBetween((short)0, (short)99).When(r => r.JerseyNumber.HasValue);
        RuleFor(r => r.Role).IsInEnum();
    }
}

internal sealed class UpdatePlayerRequestValidator : AbstractValidator<UpdatePlayerRequest>
{
    public UpdatePlayerRequestValidator()
    {
        RuleFor(r => r.FullName).NotEmpty().MaximumLength(100);
        RuleFor(r => r.Phone).NotEmpty().Must(p => PhoneNumbers.NormalizeIsraeli(p) is not null).WithMessage(_ => ServerText.Localize("Enter a valid Israeli phone number."));
        RuleFor(r => r.Email).EmailAddress().MaximumLength(254).When(r => !string.IsNullOrWhiteSpace(r.Email));
        RuleFor(r => r.GuardianName).MaximumLength(100);
        RuleFor(r => r.GuardianPhone)
            .Must(p => PhoneNumbers.NormalizeIsraeli(p) is not null).WithMessage(_ => ServerText.Localize("Enter a valid Israeli phone number."))
            .When(r => !string.IsNullOrWhiteSpace(r.GuardianPhone));
        RuleFor(r => r.BirthDate).Must(BirthDates.IsPlausible).WithMessage(_ => ServerText.Localize(ServerText.BirthDateInFuture));
    }
}

internal static class BirthDates
{
    /// <summary>Empty, or a real past date (a day of slack for time zones). Catches typos like 2030.</summary>
    public static bool IsPlausible(DateOnly? birthDate) =>
        birthDate is not { } date || (date <= DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1) && date.Year >= 1900);
}
