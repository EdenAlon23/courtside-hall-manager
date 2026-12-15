using Courtside.Api.Infrastructure.Auth;
using Courtside.Core.Dtos;
using Courtside.Services.Ai;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Controllers;

/// <summary>
/// AI assistant (spec 03 §4.4). Both endpoints only suggest: nothing here writes a booking or sends a message.
/// The client shows the suggestion and the user confirms through the regular endpoints (BR-08).
/// </summary>
[ApiController]
[Route("api/v1/ai")]
[Authorize(Policy = Policies.CoachOrAdmin)]
public sealed class AiController(IAiService aiService) : ControllerBase
{
    /// <summary>Free Hebrew text ("מחר ב-20:00 לשעתיים במגרש 1") to a validated booking proposal with price and availability.</summary>
    [HttpPost("booking/parse")]
    [ProducesResponseType<BookingProposalDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public Task<BookingProposalDto> ParseBooking(ParseBookingRequest request, CancellationToken ct) =>
        aiService.ParseBookingAsync(User.ToCurrentUser(), request, ct);

    /// <summary>Intent + tone to an editable Hebrew draft for a team message.</summary>
    [HttpPost("messages/draft")]
    [ProducesResponseType<MessageDraftDto>(StatusCodes.Status200OK)]
    public Task<MessageDraftDto> DraftMessage(DraftMessageRequest request, CancellationToken ct) =>
        aiService.DraftMessageAsync(User.ToCurrentUser(), request, ct);

    [HttpGet("quota")]
    public Task<AiQuotaDto> Quota(CancellationToken ct) => aiService.GetQuotaAsync(User.ToCurrentUser(), ct);
}
