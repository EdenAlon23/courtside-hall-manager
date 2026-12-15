using Courtside.Core.Abstractions;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Services.Messaging;

namespace Courtside.Services.Tests;

public sealed class OutboxRetryTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 10, 10, 0, 0, TimeSpan.Zero);

    private static MessageRecipient Row(int attempts) => new()
    {
        Id = Guid.NewGuid(),
        Channel = NotificationChannel.Sms,
        Status = DeliveryStatus.Sending,
        Attempts = attempts,
        NextAttemptAt = Now,
    };

    [Fact]
    public void Success_MarksDelivered_AndStoresProviderId()
    {
        var row = Row(1);

        OutboxProcessor.Apply(row, SendResult.Ok("SIM-1", delivered: true), Now);

        Assert.Equal(DeliveryStatus.Delivered, row.Status);
        Assert.Equal("SIM-1", row.ProviderMessageId);
        Assert.Equal(Now, row.SentAt);
    }

    [Theory]
    [InlineData(1, 20)]
    [InlineData(2, 40)]
    [InlineData(4, 160)]
    public void Failure_RequeuesWithExponentialBackoff(int attempts, int expectedSeconds)
    {
        var row = Row(attempts);

        OutboxProcessor.Apply(row, SendResult.Fail("timeout"), Now);

        Assert.Equal(DeliveryStatus.Queued, row.Status);
        Assert.Equal(Now.AddSeconds(expectedSeconds), row.NextAttemptAt);
        Assert.Equal("timeout", row.Error);
    }

    [Fact]
    public void FifthFailure_IsFinal()
    {
        var row = Row(MessageRecipient.MaxAttempts);

        OutboxProcessor.Apply(row, SendResult.Fail("provider down"), Now);

        Assert.Equal(DeliveryStatus.Failed, row.Status);
    }
}
