using Courtside.Core.Dtos;
using Courtside.Core.Entities;

namespace Courtside.Services.Teams;

internal static class TeamAccess
{
    /// <summary>BR-05: the hall admin, or the team's own coach.</summary>
    public static bool CanManage(this CurrentUser user, Team team) => user.IsAdmin || team.CoachUserId == user.UserId;
}
