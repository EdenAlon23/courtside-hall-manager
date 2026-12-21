using Courtside.Api.Infrastructure;
using Courtside.Api.Infrastructure.Auth;
using Courtside.Core.Dtos;
using Courtside.Services.Privacy;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Courtside.Api.Controllers;

/// <summary>The signed-in user's privacy rights: download all their data, or delete their account.</summary>
[ApiController]
[Route("api/v1/me")]
[Authorize]
public sealed class PrivacyController(IPrivacyService privacyService) : ControllerBase
{
    /// <summary>Everything stored about the signed-in user, as JSON (right of access).</summary>
    [HttpGet("data")]
    [ProducesResponseType<MyDataExportDto>(StatusCodes.Status200OK)]
    public async Task<MyDataExportDto> ExportData(CancellationToken ct)
    {
        // Personal data: never kept by a browser or proxy cache.
        Response.Headers.CacheControl = "no-store";
        return await privacyService.ExportMyDataAsync(User.GetUserId(), ct);
    }

    /// <summary>Deletes the account (anonymizes it and signs out everywhere). Needs the password. Demo accounts get 403.</summary>
    [HttpPost("delete")]
    [EnableRateLimiting(ApiServiceCollectionExtensions.AuthRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    public async Task<IActionResult> DeleteAccount(DeleteAccountRequest request, CancellationToken ct)
    {
        await privacyService.DeleteMyAccountAsync(User.GetUserId(), request, ct);
        RefreshTokenCookie.Clear(Response);
        return NoContent();
    }
}
