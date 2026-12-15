using Courtside.Core.Dtos;
using Courtside.Core.Entities;

namespace Courtside.Services.Users;

internal static class UserMappings
{
    public static UserDto ToDto(this User user) =>
        new(user.Id, user.FullName, user.Email, user.PhoneE164, user.Role, user.IsActive);
}
