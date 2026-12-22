using Courtside.Core.Dtos;
using Courtside.Core.Entities;

namespace Courtside.Services.Users;

internal static class UserMappings
{
    public static UserDto ToDto(this User user) =>
        new(user.Id, user.FullName, user.Email, user.PhoneE164, user.Role, user.IsActive);

    /// <summary>The user-administration shape (A2/A4): adds <see cref="User.IsSharedDemo"/> and the connected player, if any.</summary>
    public static AdminUserDto ToAdminDto(this User user, Player? connectedPlayer) =>
        new(user.Id, user.FullName, user.Email, user.PhoneE164, user.Role, user.IsActive, user.IsSharedDemo, connectedPlayer?.ToConnectedDto());

    public static ConnectedPlayerDto ToConnectedDto(this Player player) =>
        new(player.Id, player.FullName, [.. player.Memberships.Select(m => m.Team!.Name).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal)]);
}
