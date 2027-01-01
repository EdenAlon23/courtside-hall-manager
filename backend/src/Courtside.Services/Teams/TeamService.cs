using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Teams;

public interface ITeamService
{
    /// <summary>Active teams the caller can book for (admin: all, coach: own). Used by the booking form.</summary>
    Task<IReadOnlyList<TeamSummaryDto>> ListForAsync(CurrentUser user, CancellationToken ct);

    /// <summary>Teams page: admin all, coach own, player the teams they are rostered on.</summary>
    Task<IReadOnlyList<TeamDetailsDto>> ListDetailsAsync(CurrentUser user, bool includeInactive, CancellationToken ct);

    Task<TeamDetailsDto> GetAsync(CurrentUser user, Guid id, CancellationToken ct);
    Task<TeamDetailsDto> CreateAsync(CurrentUser user, UpsertTeamRequest request, CancellationToken ct);
    Task<TeamDetailsDto> UpdateAsync(CurrentUser user, Guid id, UpsertTeamRequest request, CancellationToken ct);
    Task<IReadOnlyList<CoachOptionDto>> ListCoachesAsync(CurrentUser user, CancellationToken ct);
}

internal sealed class TeamService(
    ITeamRepository teams,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IClock clock,
    IValidator<UpsertTeamRequest> validator) : ITeamService
{
    public async Task<IReadOnlyList<TeamSummaryDto>> ListForAsync(CurrentUser user, CancellationToken ct)
    {
        if (user.Role == UserRole.Player)
        {
            return [];
        }

        var list = await teams.ListActiveAsync(user.IsAdmin ? null : user.UserId, demoOnly: user.IsSharedDemo, ct);
        return [.. list.Select(t => new TeamSummaryDto(t.Id, t.Name, t.AgeGroup, t.Color, t.CoachUserId, t.Coach?.FullName ?? string.Empty, t.ImageUpdatedAt))];
    }

    public async Task<IReadOnlyList<TeamDetailsDto>> ListDetailsAsync(CurrentUser user, bool includeInactive, CancellationToken ct)
    {
        var list = user.Role switch
        {
            UserRole.Admin => await teams.ListAsync(includeInactive, null, null, demoOnly: user.IsSharedDemo, ct),
            UserRole.Coach => await teams.ListAsync(includeInactive, user.UserId, null, demoOnly: user.IsSharedDemo, ct),
            _ => await teams.ListAsync(false, null, user.UserId, demoOnly: false, ct),
        };
        var counts = await teams.CountMembersAsync([.. list.Select(t => t.Id)], ct);
        return [.. list.Select(t => ToDto(t, counts.GetValueOrDefault(t.Id), user))];
    }

    public async Task<TeamDetailsDto> GetAsync(CurrentUser user, Guid id, CancellationToken ct)
    {
        var visible = await ListDetailsAsync(user, includeInactive: true, ct);
        return visible.FirstOrDefault(t => t.Id == id) ?? throw new NotFoundException(nameof(Team), id);
    }

    public async Task<TeamDetailsDto> CreateAsync(CurrentUser user, UpsertTeamRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        if (await teams.NameExistsAsync(request.Name.Trim(), null, ct))
        {
            throw new ConflictException("A team with this name already exists.");
        }

        Team team = null!;
        await unitOfWork.ExecuteSeriallyAsync(async opCt =>
        {
            var coach = await ResolveCoachAsync(user, request.CoachUserId, opCt);
            team = new Team
            {
                Id = Guid.CreateVersion7(),
                Name = request.Name.Trim(),
                AgeGroup = Clean(request.AgeGroup),
                Color = request.Color.ToUpperInvariant(),
                IsActive = true,
                CoachUserId = coach.Id,
                Coach = coach,
                CreatedAt = clock.UtcNow,
            };
            teams.Add(team);
        }, ct);
        return ToDto(team, 0, user);
    }

    public async Task<TeamDetailsDto> UpdateAsync(CurrentUser user, Guid id, UpsertTeamRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        Team team = null!;
        await unitOfWork.ExecuteSeriallyAsync(async opCt =>
        {
            await teams.LockAsync(id, opCt);
            team = await ApplyUpdateAsync(user, id, request, opCt);
        }, ct);

        var counts = await teams.CountMembersAsync([team.Id], ct);
        return ToDto(team, counts.GetValueOrDefault(team.Id), user);
    }

    private async Task<Team> ApplyUpdateAsync(CurrentUser user, Guid id, UpsertTeamRequest request, CancellationToken ct)
    {
        var team = await teams.GetByIdAsync(id, ct);
        if (team is null || !user.CanManage(team))
        {
            throw new NotFoundException(nameof(Team), id);
        }
        if (await teams.NameExistsAsync(request.Name.Trim(), id, ct))
        {
            throw new ConflictException("A team with this name already exists.");
        }

        if (request.CoachUserId is { } coachId && coachId != team.CoachUserId)
        {
            // Only the hall admin reassigns a team; a coach cannot hand their team (and its players' phones) to someone else.
            if (!user.IsAdmin)
            {
                throw new ForbiddenException("Only the hall manager can change a team's coach.");
            }
            team.Coach = await ResolveCoachAsync(user, coachId, ct);
            team.CoachUserId = coachId;
        }
        else if (request.IsActive && !team.IsActive && !CanCoach(await LoadCoachForUpdateAsync(team.CoachUserId, ct)))
        {
            // While a team is inactive its coach may move to another role, so check again before it comes back.
            throw new ConflictException(ServerText.Localize(ServerText.TeamNeedsCoach));
        }

        team.Name = request.Name.Trim();
        team.AgeGroup = Clean(request.AgeGroup);
        team.Color = request.Color.ToUpperInvariant();
        team.IsActive = request.IsActive;
        return team;
    }

    public async Task<IReadOnlyList<CoachOptionDto>> ListCoachesAsync(CurrentUser user, CancellationToken ct) =>
        [.. (await users.ListStaffAsync(demoOnly: user.IsSharedDemo, ct)).Select(u => new CoachOptionDto(u.Id, u.FullName))];

    private async Task<User> ResolveCoachAsync(CurrentUser user, Guid? requestedCoachId, CancellationToken ct)
    {
        var coachId = user.IsAdmin ? requestedCoachId ?? user.UserId : user.UserId;
        var coach = await LoadCoachForUpdateAsync(coachId, ct);
        // A demo account doesn't learn that a real coach's id exists: the same answer as for an unknown one.
        if (!CanCoach(coach) || (user.IsSharedDemo && !coach.IsSharedDemo))
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["coachUserId"] = ["The coach must be an active coach or admin."] });
        }
        return coach;
    }

    /// <summary>
    /// Locks the account until the team is saved. A role change to Player locks the same row and then looks for active
    /// teams, so whichever comes second sees what the first one committed.
    /// </summary>
    private Task<User?> LoadCoachForUpdateAsync(Guid coachId, CancellationToken ct) => users.GetByIdForUpdateAsync(coachId, ct);

    private static bool CanCoach([NotNullWhen(true)] User? user) =>
        user is { IsActive: true, Role: UserRole.Coach or UserRole.Admin };

    private static TeamDetailsDto ToDto(Team t, int playerCount, CurrentUser user) =>
        new(t.Id, t.Name, t.AgeGroup, t.Color, t.IsActive, t.CoachUserId, t.Coach?.FullName ?? string.Empty, playerCount, user.CanManage(t), t.ImageUpdatedAt);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

internal sealed partial class UpsertTeamRequestValidator : AbstractValidator<UpsertTeamRequest>
{
    public UpsertTeamRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(80);
        RuleFor(r => r.AgeGroup).MaximumLength(30);
        RuleFor(r => r.Color).NotEmpty().Matches(HexColor()).WithMessage(_ => ServerText.Localize("Color must be #RRGGBB."));
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();
}
