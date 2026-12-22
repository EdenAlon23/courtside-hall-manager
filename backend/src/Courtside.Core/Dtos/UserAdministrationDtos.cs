using Courtside.Core.Enums;

namespace Courtside.Core.Dtos;

/// <summary>The player card connected to an account (user-administration contract, story A2/A4).</summary>
public sealed record ConnectedPlayerDto(Guid PlayerId, string FullName, IReadOnlyList<string> TeamNames);

/// <summary>
/// One row in the admin's user list, and the response of changing a role/status or connecting/disconnecting a card.
/// Distinct from <see cref="UserDto"/> (sign-in/profile), whose shape never changes.
/// </summary>
public sealed record AdminUserDto(
    Guid Id,
    string FullName,
    string Email,
    string? Phone,
    UserRole Role,
    bool IsActive,
    bool IsSharedDemo,
    ConnectedPlayerDto? Player);

/// <summary>A card that could be connected to an account: not yet connected to anyone, and on at least one team.</summary>
public sealed record PlayerCandidateDto(Guid PlayerId, string FullName, string PhoneMasked, IReadOnlyList<string> TeamNames, bool PhoneMatches);

public sealed record ConnectPlayerRequest(Guid PlayerId);
