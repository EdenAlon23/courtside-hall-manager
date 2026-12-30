using Courtside.Api.Infrastructure.Auth;
using Courtside.Core.Dtos;
using Courtside.Services.Home;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Controllers;

[ApiController]
[Route("api/v1/me/home")]
[Authorize]
public sealed class HomeController(IHomeService homeService) : ControllerBase
{
    /// <summary>The signed-in user's day: next event, unread messages, today's bookings, and numbers for their role.</summary>
    [HttpGet]
    [ProducesResponseType<HomeSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public Task<HomeSummaryDto> Get(CancellationToken ct) => homeService.GetAsync(User.ToCurrentUser(), ct);
}
