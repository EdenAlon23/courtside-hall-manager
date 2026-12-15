using Courtside.Core.Dtos;

namespace Courtside.Services.Auth;

public interface IAuthService
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, string? ipAddress, CancellationToken ct);
    Task<AuthResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct);
    Task<AuthResult> RefreshAsync(string rawRefreshToken, string? ipAddress, CancellationToken ct);
    Task LogoutAsync(string? rawRefreshToken, CancellationToken ct);
    Task<UserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct);
}
