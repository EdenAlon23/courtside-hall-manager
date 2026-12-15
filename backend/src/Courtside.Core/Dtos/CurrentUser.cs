using Courtside.Core.Enums;

namespace Courtside.Core.Dtos;

/// <summary>The authenticated caller, passed from the API layer so services can apply ownership rules (BR-05) without knowing about HTTP.</summary>
public sealed record CurrentUser(Guid UserId, UserRole Role)
{
    public bool IsAdmin => Role == UserRole.Admin;
}
