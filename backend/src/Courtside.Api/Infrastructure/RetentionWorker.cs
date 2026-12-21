using Courtside.Services.Privacy;

namespace Courtside.Api.Infrastructure;

/// <summary>
/// Runs the retention purge shortly after start-up and then every few hours. The free Render instance sleeps when idle,
/// so a fixed daily time would often be missed; running on every wake-up keeps the data within its retention periods.
/// Disabled with Privacy:RetentionWorkerEnabled=false (integration tests call IDataRetentionService directly).
/// </summary>
internal sealed partial class RetentionWorker(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<RetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Privacy:RetentionWorkerEnabled", true))
        {
            return;
        }

        // Let start-up (migrations, seeding, the first requests after a cold start) finish first.
        await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(Math.Max(1, configuration.GetValue("Privacy:RetentionIntervalHours", 6))));
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<IDataRetentionService>().PurgeExpiredAsync(stoppingToken);
                LogPurged(logger, result.RefreshTokens, result.Messages, result.AiUsageLogs, result.OrphanPlayers);
            }
#pragma warning disable CA1031 // A failed run (e.g. Neon cold start) is retried on the next tick; it must not stop the host.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                LogFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Retention purge: {Tokens} refresh tokens, {Messages} messages, {AiLogs} AI usage rows, {Players} orphan players")]
    private static partial void LogPurged(ILogger logger, int tokens, int messages, int aiLogs, int players);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Retention purge failed; will retry on the next tick")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
