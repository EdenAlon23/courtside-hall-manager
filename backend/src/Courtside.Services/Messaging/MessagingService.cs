using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Teams;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Messaging;

public interface IMessagingService
{
    /// <summary>Writes the message and one outbox row per (player, channel) in one transaction. Delivery happens in the background.</summary>
    Task<MessageDto> SendAsync(CurrentUser user, SendMessageRequest request, CancellationToken ct);

    Task<IReadOnlyList<MessageDto>> ListAsync(CurrentUser user, Guid? teamId, CancellationToken ct);
    Task<IReadOnlyList<MessageRecipientDto>> GetRecipientsAsync(CurrentUser user, Guid messageId, CancellationToken ct);
    Task<IReadOnlyList<InboxItemDto>> GetInboxAsync(CurrentUser user, CancellationToken ct);

    /// <summary>How many of the messages <see cref="GetInboxAsync"/> lists are unread. 0 without a player card.</summary>
    Task<int> CountUnreadAsync(CurrentUser user, CancellationToken ct);

    Task MarkReadAsync(CurrentUser user, Guid inboxItemId, CancellationToken ct);
}

internal sealed class MessagingService(
    IMessageRepository messages,
    ITeamRepository teams,
    IPlayerRepository players,
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditTrail audit,
    IValidator<SendMessageRequest> validator) : IMessagingService
{
    private const int HistorySize = 50;

    /// <summary>A second identical send by the same coach inside this window is treated as a double click.</summary>
    public static readonly TimeSpan DuplicateWindow = TimeSpan.FromSeconds(30);

    // One send at a time per sender, so two parallel double-click requests can't both pass the duplicate check.
    // Render runs a single instance; with several instances this would need a DB-level guard.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, SemaphoreSlim> SendLocks = new();

    public async Task<MessageDto> SendAsync(CurrentUser user, SendMessageRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var gate = SendLocks.GetOrAdd(user.UserId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            return await SendCoreAsync(user, request, ct);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<MessageDto> SendCoreAsync(CurrentUser user, SendMessageRequest request, CancellationToken ct)
    {
        var (team, recipients) = await ResolveRecipientsAsync(user, request, ct);
        if (await messages.RecentDuplicateExistsAsync(user.UserId, team?.Id, request.Body.Trim(), clock.UtcNow - DuplicateWindow, ct))
        {
            throw new ConflictException(ServerText.Localize(ServerText.DuplicateMessage));
        }

        if (recipients.Count == 0)
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["playerIds"] = ["There is no one to send to."] });
        }

        var now = clock.UtcNow;
        var message = new Message
        {
            Id = Guid.CreateVersion7(),
            SenderUserId = user.UserId,
            TeamId = team?.Id,
            Subject = string.IsNullOrWhiteSpace(request.Subject) ? null : request.Subject.Trim(),
            Body = request.Body.Trim(),
            IsAiAssisted = request.IsAiAssisted,
            CreatedAt = now,
        };

        foreach (var player in recipients)
        {
            foreach (var channel in request.Channels.Distinct())
            {
                var (destination, skipReason) = ResolveDestination(player, channel);
                message.Recipients.Add(new MessageRecipient
                {
                    Id = Guid.CreateVersion7(),
                    MessageId = message.Id,
                    PlayerId = player.Id,
                    Channel = channel,
                    Destination = destination,
                    Status = skipReason is null ? DeliveryStatus.Queued : DeliveryStatus.Skipped,
                    Error = skipReason,
                    NextAttemptAt = now,
                });
            }
        }

        messages.Add(message);
        audit.Record(AuditActions.MessageSent, nameof(Message), message.Id.ToString(),
            new { teamId = message.TeamId, recipients = message.Recipients.Count, skipped = message.Recipients.Count(r => r.Status == DeliveryStatus.Skipped) });
        await unitOfWork.SaveChangesAsync(ct);
        return ToDto(message, team?.Name, string.Empty);
    }

    public async Task<IReadOnlyList<MessageDto>> ListAsync(CurrentUser user, Guid? teamId, CancellationToken ct)
    {
        if (user.Role == UserRole.Player)
        {
            throw new ForbiddenException();
        }
        var list = await messages.ListAsync(teamId, user.IsAdmin ? null : user.UserId, demoOnly: user.IsSharedDemo, HistorySize, ct);
        return [.. list.Select(m => ToDto(m, m.Team?.Name, m.Sender?.FullName ?? string.Empty))];
    }

    public async Task<IReadOnlyList<MessageRecipientDto>> GetRecipientsAsync(CurrentUser user, Guid messageId, CancellationToken ct)
    {
        var message = await messages.GetByIdAsync(messageId, demoRecipientsOnly: user.IsSharedDemo, ct);
        if (message is null || !user.CanSee(message))
        {
            throw new NotFoundException(nameof(Message), messageId);
        }
        return [.. message.Recipients
            .OrderBy(r => r.Player?.FullName).ThenBy(r => r.Channel)
            .Select(r => new MessageRecipientDto(
                r.Id, r.PlayerId, r.Player?.FullName ?? string.Empty, r.Channel, MaskDestination(r, user), r.Status, r.Attempts, r.Error, r.SentAt, r.ReadAt))];
    }

    public async Task<IReadOnlyList<InboxItemDto>> GetInboxAsync(CurrentUser user, CancellationToken ct)
    {
        var me = await players.GetByUserIdAsync(user.UserId, ct);
        if (me is null)
        {
            return [];
        }
        var rows = await messages.GetInboxAsync(me.Id, HistorySize, ct);
        return [.. rows.Select(r => new InboxItemDto(
            r.Id, r.MessageId, r.Message!.Team?.Name, r.Message.Sender?.FullName ?? string.Empty,
            r.Message.Subject, r.Message.Body, r.Message.CreatedAt, r.ReadAt.HasValue))];
    }

    public async Task<int> CountUnreadAsync(CurrentUser user, CancellationToken ct) =>
        await players.GetByUserIdAsync(user.UserId, ct) is { } me ? await messages.CountUnreadInboxAsync(me.Id, HistorySize, ct) : 0;

    public async Task MarkReadAsync(CurrentUser user, Guid inboxItemId, CancellationToken ct)
    {
        var me = await players.GetByUserIdAsync(user.UserId, ct);
        var row = await messages.GetRecipientAsync(inboxItemId, ct);
        if (me is null || row is null || row.PlayerId != me.Id || row.Channel != NotificationChannel.InApp)
        {
            throw new NotFoundException(nameof(MessageRecipient), inboxItemId);
        }
        row.ReadAt ??= clock.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Team message: the whole roster, or a subset of it (e.g. "remind those who did not answer").
    /// Direct message without a team: each player must be on a team the sender manages.
    /// </summary>
    private async Task<(Team? Team, List<Player> Players)> ResolveRecipientsAsync(CurrentUser user, SendMessageRequest request, CancellationToken ct)
    {
        if (request.TeamId is { } teamId)
        {
            var team = await teams.GetByIdAsync(teamId, ct);
            if (team is null || !user.CanManage(team))
            {
                throw new NotFoundException(nameof(Team), teamId);
            }
            var roster = (await players.GetRosterAsync(teamId, ct)).Select(m => m.Player!).ToList();
            if (request.PlayerIds is { Count: > 0 } subset)
            {
                var wanted = subset.ToHashSet();
                roster = [.. roster.Where(p => wanted.Contains(p.Id))];
                if (roster.Count != wanted.Count)
                {
                    throw new RequestValidationException(new Dictionary<string, string[]> { ["playerIds"] = ["Some players are not on this team."] });
                }
            }
            return (team, roster);
        }

        var result = new List<Player>();
        foreach (var playerId in request.PlayerIds!.Distinct())
        {
            var player = await players.GetByIdAsync(playerId, ct);
            if (player is null || !user.CanReach(player))
            {
                throw new NotFoundException(nameof(Player), playerId);
            }
            result.Add(player);
        }
        return (null, result);
    }

    /// <summary>Applies BR-06 at send time: no consent means SMS/WhatsApp rows are written as Skipped, with the reason, and never sent.</summary>
    private static (string? Destination, string? SkipReason) ResolveDestination(Player player, NotificationChannel channel) => channel switch
    {
        NotificationChannel.InApp => player.UserId.HasValue ? ("app", null) : (null, "The player has no app account."),
        NotificationChannel.Sms or NotificationChannel.WhatsApp =>
            player.ConsentMessaging ? (player.PhoneE164, null) : (player.PhoneE164, "No messaging consent (BR-06)."),
        NotificationChannel.Email => player.Email is { } email ? (email, null) : (null, "The player has no e-mail address."),
        _ => (null, "Unsupported channel."),
    };

    /// <summary>Delivery reports mask SMS/WhatsApp destinations (see <see cref="PhoneNumbers.Mask"/>), and for a demo account the e-mail too.</summary>
    private static string? MaskDestination(MessageRecipient r, CurrentUser user) => r.Channel switch
    {
        NotificationChannel.Sms or NotificationChannel.WhatsApp => PhoneNumbers.Mask(r.Destination),
        NotificationChannel.Email when user.IsSharedDemo && r.Destination is { Length: > 0 } email => $"{email[0]}***@***",
        _ => r.Destination,
    };

    private static MessageDto ToDto(Message m, string? teamName, string senderName)
    {
        var rows = m.Recipients;
        return new MessageDto(
            m.Id,
            m.TeamId,
            teamName,
            senderName,
            m.Subject,
            m.Body,
            m.IsAiAssisted,
            m.CreatedAt,
            rows.Select(r => r.PlayerId).Distinct().Count(),
            new DeliverySummaryDto(
                rows.Count(r => r.Status is DeliveryStatus.Queued or DeliveryStatus.Sending),
                rows.Count(r => r.Status == DeliveryStatus.Sent),
                rows.Count(r => r.Status == DeliveryStatus.Delivered),
                rows.Count(r => r.Status == DeliveryStatus.Failed),
                rows.Count(r => r.Status == DeliveryStatus.Skipped)));
    }
}

internal sealed class SendMessageRequestValidator : AbstractValidator<SendMessageRequest>
{
    public SendMessageRequestValidator()
    {
        RuleFor(r => r.Body).NotEmpty().MaximumLength(2000);
        RuleFor(r => r.Subject).MaximumLength(120);
        RuleFor(r => r.Channels).NotEmpty().WithMessage(_ => ServerText.Localize("Choose at least one channel."));
        RuleForEach(r => r.Channels).IsInEnum();
        RuleFor(r => r.PlayerIds).NotEmpty().When(r => r.TeamId is null).WithMessage(_ => ServerText.Localize("Choose a team or players."));
        RuleFor(r => r.PlayerIds).Must(p => p is null || p.Count <= 200).WithMessage(_ => ServerText.Localize("At most 200 recipients."));
    }
}
