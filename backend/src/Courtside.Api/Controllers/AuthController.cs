using Courtside.Api.Infrastructure;
using Courtside.Api.Infrastructure.Auth;
using Courtside.Core.Dtos;
using Courtside.Services.Auth;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Courtside.Api.Controllers;

/// <summary>Registration, sign-in and session refresh. Thin: all rules live in IAuthService.</summary>
[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting(ApiServiceCollectionExtensions.AuthRateLimitPolicy)]
public sealed class AuthController(IAuthService authService, IConfiguration configuration) : ControllerBase
{
    /// <summary>Creates a Player account and signs it in.</summary>
    [HttpPost("register")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct)
    {
        var result = await authService.RegisterAsync(request, ClientIp, ct);
        RefreshTokenCookie.Write(Response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return Created("/api/v1/auth/me", result.Response);
    }

    /// <summary>Signs in. Returns the access token; the refresh token is set as an HttpOnly cookie.</summary>
    [HttpPost("login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await authService.LoginAsync(request, ClientIp, ct);
        RefreshTokenCookie.Write(Response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return Ok(result.Response);
    }

    /// <summary>Rotates the refresh cookie and returns a new access token.</summary>
    [HttpPost("refresh")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken ct)
    {
        if (!IsTrustedOrigin())
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Untrusted origin.");
        }

        var token = RefreshTokenCookie.Read(Request);
        if (string.IsNullOrEmpty(token))
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Session expired.");
        }

        try
        {
            var result = await authService.RefreshAsync(token, ClientIp, ct);
            RefreshTokenCookie.Write(Response, result.RefreshToken, result.RefreshTokenExpiresAt);
            return Ok(result.Response);
        }
        catch (Core.Exceptions.AuthenticationFailedException)
        {
            RefreshTokenCookie.Clear(Response);
            throw;
        }
    }

    /// <summary>Revokes the current refresh token and clears the cookie.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await authService.LogoutAsync(RefreshTokenCookie.Read(Request), ct);
        RefreshTokenCookie.Clear(Response);
        return NoContent();
    }

    /// <summary>The signed-in user's profile.</summary>
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    public Task<UserDto> Me(CancellationToken ct) => authService.GetCurrentUserAsync(User.GetUserId(), ct);

    /// <summary>Updates the signed-in user's name and phone. Shared demo accounts get 403.</summary>
    [Authorize]
    [HttpPut("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<UserDto> UpdateMe(UpdateProfileRequest request, CancellationToken ct) =>
        authService.UpdateProfileAsync(User.GetUserId(), request, ct);

    /// <summary>Changes the password and signs out every other session; this one gets a new refresh cookie.</summary>
    [Authorize]
    [HttpPost("change-password")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    public async Task<ActionResult<AuthResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var result = await authService.ChangePasswordAsync(User.GetUserId(), request, ClientIp, ct);
        RefreshTokenCookie.Write(Response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return Ok(result.Response);
    }

    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// Defense in depth on top of SameSite=Strict: when the browser sends an Origin header for the
    /// cookie-authenticated refresh call, it must be one of our configured front-end origins.
    /// </summary>
    private bool IsTrustedOrigin()
    {
        var origin = Request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin))
        {
            return true;
        }

        var allowed = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        return allowed.Contains(origin, StringComparer.OrdinalIgnoreCase);
    }
}
