using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Enums;

namespace Courtside.Services.Teams;

public interface ITeamService
{
    Task<IReadOnlyList<TeamSummaryDto>> ListForAsync(CurrentUser user, CancellationToken ct);
}

/// <summary>Read-only team list for the booking form. Full team and roster management is Sprint S3.</summary>
internal sealed class TeamService(ITeamRepository teams) : ITeamService
{
    public async Task<IReadOnlyList<TeamSummaryDto>> ListForAsync(CurrentUser user, CancellationToken ct)
    {
        if (user.Role == UserRole.Player)
        {
            return [];
        }

        var list = await teams.ListActiveAsync(user.IsAdmin ? null : user.UserId, ct);
        return [.. list.Select(t => new TeamSummaryDto(t.Id, t.Name, t.AgeGroup, t.Color, t.CoachUserId, t.Coach?.FullName ?? string.Empty))];
    }
}
