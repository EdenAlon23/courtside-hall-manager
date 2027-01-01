using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Teams;

public interface IRosterImportService
{
    /// <summary>
    /// Team existence and coach-or-admin authorization only (404), with no file or privacy-notice check. The API
    /// layer calls this before it even reads the upload, so a caller who cannot manage the team always gets 404
    /// first and never a 400 that would otherwise leak the team's existence or state.
    /// </summary>
    Task EnsureTeamAccessAsync(CurrentUser user, Guid teamId, CancellationToken ct);

    /// <summary>
    /// Reads the roster CSV (already read into memory by the API layer, which owns the HTTP upload and the 64 KB
    /// size check), validates every row with the same rules as adding one player by hand, and - only when
    /// <paramref name="dryRun"/> is false and every row is valid - saves all players in one transaction (C3 rule 1).
    /// </summary>
    Task<RosterImportResultDto> ImportAsync(
        CurrentUser user, Guid teamId, byte[] fileBytes, bool privacyNoticeGiven, bool dryRun, CancellationToken ct);
}

/// <summary>
/// CSV roster import (C3). Parsing and per-row business rules are pure (<see cref="RosterImportParser"/>); this
/// service only adds I/O: loading the team and its current roster (for the jersey/duplicate checks, rules 3-4),
/// reusing <see cref="RosterService.ApplyContactDetails"/> so a player born here looks exactly like one added by
/// hand, and saving.
/// </summary>
internal sealed class RosterImportService(
    ITeamRepository teams,
    IPlayerRepository players,
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditTrail audit,
    IValidator<AddPlayerToTeamRequest> rowValidator) : IRosterImportService
{
    // The order the contract lists the row fields in; also the order errors come back in for one row.
    private static readonly string[] FieldOrder =
        ["fullName", "phone", "jerseyNumber", "email", "birthDate", "guardianName", "guardianPhone"];

    public Task EnsureTeamAccessAsync(CurrentUser user, Guid teamId, CancellationToken ct) => GetManagedTeamAsync(user, teamId, ct);

    public async Task<RosterImportResultDto> ImportAsync(
        CurrentUser user, Guid teamId, byte[] fileBytes, bool privacyNoticeGiven, bool dryRun, CancellationToken ct)
    {
        // Team existence/authorization (404) always comes first, so a caller who cannot manage the team never
        // learns anything about it - not even that its privacy notice is unconfirmed - from a 400 instead.
        await GetManagedTeamAsync(user, teamId, ct);

        if (!dryRun && !privacyNoticeGiven)
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["privacyNoticeGiven"] = [ServerText.Localize(ServerText.PlayerNoticeRequired)],
            });
        }

        var parsed = RosterImportParser.Parse(fileBytes);
        if (!parsed.IsValid)
        {
            throw new RequestValidationException(parsed.FileErrors);
        }

        if (dryRun)
        {
            return await CheckAndSaveAsync(user, teamId, parsed.Rows, dryRun, ct);
        }

        // Under the team's lock, a double click's second request sees the first one's players and reports them as
        // duplicates (rule 1) instead of saving everyone twice.
        RosterImportResultDto result = null!;
        await unitOfWork.ExecuteSeriallyAsync(async opCt =>
        {
            await teams.LockAsync(teamId, opCt);
            result = await CheckAndSaveAsync(user, teamId, parsed.Rows, dryRun, opCt);
        }, ct);
        return result;
    }

    /// <summary>Validates every row against the current roster and, when saving, queues the players on the unit of work.</summary>
    private async Task<RosterImportResultDto> CheckAndSaveAsync(
        CurrentUser user, Guid teamId, IReadOnlyList<RosterImportRawRow> rawRows, bool dryRun, CancellationToken ct)
    {
        var team = await GetManagedTeamAsync(user, teamId, ct);

        // Rule 6: only this team's roster is consulted, so a clash never reveals a phone used on another team.
        var existingRoster = await players.GetRosterAsync(teamId, ct);
        var seenJerseys = new HashSet<short>(existingRoster.Where(m => m.JerseyNumber.HasValue).Select(m => m.JerseyNumber!.Value));
        // A player whose phone the caller can't see is skipped: "already on the team" would confirm a guessed number.
        var seenNamePhones = new HashSet<(string Name, string Phone)>(
            existingRoster.Where(m => !user.IsContactHidden(m.Player!)).Select(m => (RosterImportParser.NormalizeName(m.Player!.FullName), m.Player!.PhoneE164)));

        var now = clock.UtcNow;
        var rows = new List<RosterImportRowDto>();
        var newPlayers = new List<(Player Player, TeamMember Membership)>();

        foreach (var raw in rawRows)
        {
            var (dto, player, membership) = await BuildRowAsync(raw, team, user, now, seenJerseys, seenNamePhones, ct);
            rows.Add(dto);
            if (player is not null && membership is not null)
            {
                newPlayers.Add((player, membership));
            }
        }

        var validRows = rows.Count(r => r.Errors.Count == 0);
        var saved = false;
        var importedCount = 0;

        // Rule 1: all or nothing, and never while dry-running.
        if (!dryRun && validRows == rows.Count)
        {
            foreach (var (player, membership) in newPlayers)
            {
                players.Add(player);
                players.AddMembership(membership);
            }
            // Rule 7: the count only, never names or phones.
            audit.Record(AuditActions.RosterImported, nameof(Team), teamId.ToString(), new { teamId, count = newPlayers.Count });
            saved = true;
            importedCount = newPlayers.Count;
        }

        return new RosterImportResultDto(dryRun, saved, rows.Count, validRows, importedCount, rows);
    }

    private async Task<(RosterImportRowDto Dto, Player? Player, TeamMember? Membership)> BuildRowAsync(
        RosterImportRawRow raw,
        Team team,
        CurrentUser user,
        DateTimeOffset now,
        HashSet<short> seenJerseys,
        HashSet<(string Name, string Phone)> seenNamePhones,
        CancellationToken ct)
    {
        var errors = new Dictionary<string, List<string>>();

        var birthDateOk = RosterImportParser.TryParseBirthDate(raw.BirthDate, out var birthDate);
        if (!birthDateOk)
        {
            AddError(errors, "birthDate", ServerText.Localize(ServerText.RosterImportBirthDateFormat));
        }
        var jerseyNumber = RosterImportParser.TryParseJerseyNumber(raw.JerseyNumber);
        if (RosterImportParser.IsJerseyNumberInvalid(raw.JerseyNumber))
        {
            // Rule 2: a jersey cell that is filled in but not a whole number is a validation error, not just "no
            // number" - the response still shows jerseyNumber as null (it isn't a number either way).
            AddError(errors, "jerseyNumber", ServerText.Localize(ServerText.RosterImportJerseyNotANumber));
        }

        // Rule 2: the same request shape, and the same registered validator, as adding one player by hand.
        var request = new AddPlayerToTeamRequest(
            PlayerId: null,
            FullName: raw.FullName,
            Phone: raw.Phone,
            Email: raw.Email,
            BirthDate: birthDateOk ? birthDate : null,
            GuardianName: raw.GuardianName,
            GuardianPhone: raw.GuardianPhone,
            ConsentMessaging: false,
            JerseyNumber: jerseyNumber,
            Role: MemberRole.Player,
            PrivacyNoticeGiven: true, // the coach already confirmed this once, for the whole file
            ConsentGivenBy: null);

        var validation = await rowValidator.ValidateAsync(request, ct);
        foreach (var (field, messages) in validation.ToFieldErrors())
        {
            errors[field] = [.. messages];
        }

        var normalizedPhone = PhoneNumbers.NormalizeIsraeli(raw.Phone);

        // Rule 3: a jersey number taken on the team or by an earlier row is an error on the later row.
        if (jerseyNumber is { } jersey && !errors.ContainsKey("jerseyNumber") && !seenJerseys.Add(jersey))
        {
            AddError(errors, "jerseyNumber", ServerText.Localize(ServerText.RosterImportJerseyDuplicate));
        }

        // Rule 4: the same name and phone as a player on the team, or an earlier row, errors on fullName.
        // The same phone with a different name is fine (siblings), so the key is the pair, not the phone alone.
        if (normalizedPhone is not null && !errors.ContainsKey("fullName") && !errors.ContainsKey("phone"))
        {
            var key = (RosterImportParser.NormalizeName(raw.FullName), normalizedPhone);
            if (!seenNamePhones.Add(key))
            {
                AddError(errors, "fullName", ServerText.Localize(ServerText.RosterImportNameDuplicate));
            }
        }

        var rowErrors = FieldOrder
            .Where(errors.ContainsKey)
            .SelectMany(field => errors[field].Select(message => new RosterImportRowErrorDto(field, message)))
            .ToList();

        var dto = new RosterImportRowDto(raw.Line, raw.FullName.Trim(), normalizedPhone ?? raw.Phone.Trim(), jerseyNumber, rowErrors);
        if (rowErrors.Count > 0)
        {
            return (dto, null, null);
        }

        var player = new Player
        {
            Id = Guid.CreateVersion7(),
            FullName = raw.FullName.Trim(),
            PhoneE164 = normalizedPhone!,
            CreatedAt = now,
        };
        // Rule 5: imported players start as Player with no messaging consent; consent is personal and per player.
        RosterService.ApplyContactDetails(player, raw.Email, request.BirthDate, raw.GuardianName, raw.GuardianPhone, consent: false, consentGivenBy: null, user.UserId, now);
        player.PrivacyNoticeAt = now;

        var membership = new TeamMember
        {
            TeamId = team.Id,
            Team = team,
            PlayerId = player.Id,
            Player = player,
            JerseyNumber = jerseyNumber,
            Role = MemberRole.Player,
            JoinedAt = now,
        };
        return (dto, player, membership);
    }

    private static void AddError(Dictionary<string, List<string>> errors, string field, string message)
    {
        if (!errors.TryGetValue(field, out var messages))
        {
            errors[field] = messages = [];
        }
        messages.Add(message);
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
}
