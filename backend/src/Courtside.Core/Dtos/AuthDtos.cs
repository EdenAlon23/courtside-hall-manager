using Courtside.Core.Enums;

namespace Courtside.Core.Dtos;

/// <summary><paramref name="AcceptedPrivacyPolicy"/> must be true: the notice is shown on the form (Privacy Protection Law, section 11).</summary>
public sealed record RegisterRequest(string FullName, string Email, string Password, string? Phone, bool AcceptedPrivacyPolicy = false);

public sealed record LoginRequest(string Email, string Password);

/// <summary>What a signed-in user may change about themselves. E-mail and role are not here on purpose.</summary>
public sealed record UpdateProfileRequest(string FullName, string? Phone);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record UserDto(Guid Id, string FullName, string Email, string? Phone, UserRole Role, bool IsActive);

/// <summary>Body returned to the client. The refresh token is never in the body; it travels in an HttpOnly cookie.</summary>
public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, UserDto User);

/// <summary>Internal result of a sign-in/refresh: the response body plus the raw refresh token for the cookie.</summary>
public sealed record AuthResult(AuthResponse Response, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);

public sealed record ChangeRoleRequest(UserRole Role);

public sealed record ChangeStatusRequest(bool IsActive);
