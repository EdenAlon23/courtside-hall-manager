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
    /// <remarks>
    /// Anyone can sign in to a demo account, so for it only the demo teams exist. That needs <see cref="Team.Coach"/>: a
    /// team loaded without its coach counts as a real one.
    /// </remarks>
    public static bool CanManage(this CurrentUser user, Team team) =>
        (user.IsAdmin || (user.Role == UserRole.Coach && team.CoachUserId == user.UserId)) && (!user.IsSharedDemo || IsDemoTeam(team));

    /// <summary>
    /// Whether the user may message this player or add them to another team: the hall admin anyone, the others only players
    /// on a team they manage. Needs the memberships with their teams and coaches.
    /// </summary>
    public static bool CanReach(this CurrentUser user, Player player) =>
        user is { IsAdmin: true, IsSharedDemo: false } || player.Memberships.Any(m => m.Team is { } team && user.CanManage(team));

    /// <summary>
    /// The admin sees every message, a coach what they sent and what went to their team. A demo account sees only what
    /// demo accounts sent, and not to a real team. The history query has the same rule.
    /// </summary>
    public static bool CanSee(this CurrentUser user, Message message) =>
        (user.IsAdmin || message.SenderUserId == user.UserId || message.Team?.CoachUserId == user.UserId)
        && (!user.IsSharedDemo || (message.Sender is { IsSharedDemo: true } && (message.TeamId is null || (message.Team is { } team && IsDemoTeam(team)))));

    /// <summary>On a demo team, a number outside the demo data may be a real person's that some visitor typed in.</summary>
    public static bool IsContactHidden(this CurrentUser user, Player player) => user.IsSharedDemo && !player.HasFictionalContact;

    /// <summary>
    /// Whether a demo account is kept from editing this player's details: they are hidden from it, or the card belongs to an
    /// app account. Otherwise a visitor could put a real person's details on the demo player's own card.
    /// </summary>
    public static bool IsCardLocked(this CurrentUser user, Player player) =>
        user.IsContactHidden(player) || (user.IsSharedDemo && player.UserId is not null);

    public static bool IsDemoTeam(Team team) => team.Coach is { IsSharedDemo: true };
}
