using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;

namespace Courtside.Services.Teams;

internal static class TeamAccess
{
    /// <summary>
    /// BR-05: the hall admin, or the team's own coach. The role counts too: a team keeps naming its coach after an
    /// admin takes the coach role away, and that must not leave them access to the team.
    /// </summary>
    public static bool CanManage(this CurrentUser user, Team team) =>
        user.IsAdmin || (user.Role == UserRole.Coach && team.CoachUserId == user.UserId);
}
