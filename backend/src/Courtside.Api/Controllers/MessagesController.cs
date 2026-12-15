using Courtside.Api.Infrastructure.Auth;
using Courtside.Core.Dtos;
using Courtside.Services.Messaging;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Courtside.Api.Controllers;

[ApiController]
[Route("api/v1/messages")]
[Authorize(Policy = Policies.CoachOrAdmin)]
public sealed class MessagesController(IMessagingService messagingService) : ControllerBase
{
    /// <summary>
    /// Queues a message to a team (or some of its players). Returns 202: delivery happens in the background outbox worker,
    /// so 15 SMS never hold the HTTP request. Players without consent are recorded as Skipped for SMS/WhatsApp (BR-06).
    /// </summary>
    [HttpPost]
    [ProducesResponseType<MessageDto>(StatusCodes.Status202Accepted)]
    public async Task<ActionResult<MessageDto>> Send(SendMessageRequest request, CancellationToken ct) =>
        Accepted(await messagingService.SendAsync(User.ToCurrentUser(), request, ct));

    [HttpGet]
    public Task<IReadOnlyList<MessageDto>> List([FromQuery] Guid? teamId, CancellationToken ct) =>
        messagingService.ListAsync(User.ToCurrentUser(), teamId, ct);

    /// <summary>Delivery status per player and channel (phone numbers are masked).</summary>
    [HttpGet("{id:guid}/recipients")]
    public Task<IReadOnlyList<MessageRecipientDto>> Recipients(Guid id, CancellationToken ct) =>
        messagingService.GetRecipientsAsync(User.ToCurrentUser(), id, ct);
}

[ApiController]
[Route("api/v1/me")]
[Authorize]
public sealed class MeController(IMessagingService messagingService) : ControllerBase
{
    /// <summary>In-app messages for the logged-in player.</summary>
    [HttpGet("inbox")]
    public Task<IReadOnlyList<InboxItemDto>> Inbox(CancellationToken ct) => messagingService.GetInboxAsync(User.ToCurrentUser(), ct);

    [HttpPost("inbox/{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await messagingService.MarkReadAsync(User.ToCurrentUser(), id, ct);
        return NoContent();
    }
}
