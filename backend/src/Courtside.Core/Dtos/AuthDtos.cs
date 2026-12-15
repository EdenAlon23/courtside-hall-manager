using Courtside.Core.Enums;

namespace Courtside.Core.Dtos;

public sealed record RegisterRequest(string FullName, string Email, string Password, string? Phone);

public sealed record LoginRequest(string Email, string Password);

public sealed record UserDto(Guid Id, string FullName, string Email, string? Phone, UserRole Role, bool IsActive);

/// <summary>Body returned to the client. The refresh token is never in the body; it travels in an HttpOnly cookie.</summary>
public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, UserDto User);

/// <summary>Internal result of a sign-in/refresh: the response body plus the raw refresh token for the cookie.</summary>
public sealed record AuthResult(AuthResponse Response, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);

public sealed record ChangeRoleRequest(UserRole Role);

public sealed record ChangeStatusRequest(bool IsActive);
