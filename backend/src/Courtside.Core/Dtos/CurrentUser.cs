using Courtside.Core.Enums;

namespace Courtside.Core.Dtos;

/// <summary>The authenticated caller, passed from the API layer so services can apply ownership rules (BR-05) without knowing about HTTP.</summary>
/// <param name="IsSharedDemo">One of the public demo logins: it must not see who a real person is, nor change their bookings.</param>
public sealed record CurrentUser(Guid UserId, UserRole Role, bool IsSharedDemo = false)
{
    public bool IsAdmin => Role == UserRole.Admin;
}
