using Courtside.Services.Messaging;

namespace Courtside.Api.Infrastructure;

/// <summary>
/// Hosts the outbox loop. Each tick runs in its own DI scope (fresh DbContext) and drains due rows in batches.
/// Disabled with Messaging:OutboxWorkerEnabled=false (integration tests drive IOutboxProcessor directly for determinism).
/// </summary>
internal sealed partial class OutboxWorker(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<OutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Messaging:OutboxWorkerEnabled", true))
        {
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Max(1, configuration.GetValue("Messaging:OutboxIntervalSeconds", 5)));
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                int processed;
                do
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    processed = await scope.ServiceProvider.GetRequiredService<IOutboxProcessor>().ProcessBatchAsync(stoppingToken);
                }
                while (processed > 0 && !stoppingToken.IsCancellationRequested);
            }
#pragma warning disable CA1031 // Keep the loop alive: a transient DB error (e.g. Neon cold start) must not stop message delivery for good.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                LogTickFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox tick failed; will retry on the next tick")]
    private static partial void LogTickFailed(ILogger logger, Exception exception);
}
