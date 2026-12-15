using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Entities;
using Courtside.Core.Enums;

namespace Courtside.Services.Messaging;

public interface IOutboxProcessor
{
    /// <summary>Claims and delivers one batch of due outbox rows. Returns how many rows were processed.</summary>
    Task<int> ProcessBatchAsync(CancellationToken ct);
}

/// <summary>
/// Delivery half of the transactional outbox. Failures retry with exponential backoff (20s, 40s, 80s, 160s) and
/// become Failed after <see cref="MessageRecipient.MaxAttempts"/> attempts, so a provider outage never drops a message silently.
/// </summary>
internal sealed class OutboxProcessor(
    IMessageRepository messages,
    IEnumerable<INotificationSender> senders,
    IUnitOfWork unitOfWork,
    IClock clock) : IOutboxProcessor
{
    private const int BatchSize = 50;
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan BaseBackoff = TimeSpan.FromSeconds(10);

    private readonly Dictionary<NotificationChannel, INotificationSender> _senders = senders.ToDictionary(s => s.Channel);

    public async Task<int> ProcessBatchAsync(CancellationToken ct)
    {
        var batch = await messages.ClaimOutboxBatchAsync(clock.UtcNow, Lease, BatchSize, ct);
        foreach (var row in batch)
        {
            var result = _senders.TryGetValue(row.Channel, out var sender)
                ? await SafeSendAsync(sender, row, ct)
                : SendResult.Fail($"No provider is configured for {row.Channel}.");
            Apply(row, result, clock.UtcNow);
        }

        if (batch.Count > 0)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        return batch.Count;
    }

    private static async Task<SendResult> SafeSendAsync(INotificationSender sender, MessageRecipient row, CancellationToken ct)
    {
        try
        {
            var notification = new OutgoingNotification(row.Id, row.Channel, row.Destination, row.Message?.Subject, row.Message?.Body ?? string.Empty);
            return await sender.SendAsync(notification, ct);
        }
#pragma warning disable CA1031 // A provider bug must become a retry/Failed row, not crash the worker loop.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            return SendResult.Fail(ex.GetType().Name);
        }
    }

    internal static void Apply(MessageRecipient row, SendResult result, DateTimeOffset now)
    {
        if (result.Success)
        {
            row.Status = result.Delivered ? DeliveryStatus.Delivered : DeliveryStatus.Sent;
            row.ProviderMessageId = result.ProviderMessageId;
            row.SentAt = now;
            row.Error = null;
            return;
        }

        row.Error = result.Error is { Length: > 300 } e ? e[..300] : result.Error;
        if (row.Attempts >= MessageRecipient.MaxAttempts)
        {
            row.Status = DeliveryStatus.Failed;
            return;
        }
        row.Status = DeliveryStatus.Queued;
        row.NextAttemptAt = now.Add(BaseBackoff * Math.Pow(2, row.Attempts));
    }
}
