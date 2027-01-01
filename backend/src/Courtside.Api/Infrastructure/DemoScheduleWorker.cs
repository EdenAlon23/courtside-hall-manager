using Courtside.Data.Seed;

namespace Courtside.Api.Infrastructure;

/// <summary>
/// Keeps the public demo hall booked around today. Runs a few seconds after start-up (the free Render instance sleeps and
/// wakes often, and start-up itself must not wait for it) and then every 6 hours. Only with Demo:Enabled;
/// Demo:RollingScheduleEnabled=false turns it off on its own (integration tests call DemoScheduleRefresher directly).
/// </summary>
internal sealed partial class DemoScheduleWorker(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<DemoScheduleWorker> logger) : BackgroundService
{
    private static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Demo:Enabled", false) || !configuration.GetValue("Demo:RollingScheduleEnabled", true))
        {
            return;
        }

        await Task.Delay(StartDelay, stoppingToken);
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<DemoScheduleRefresher>().RefreshAsync(stoppingToken);
                LogRefreshed(logger, result.Bookings, result.Answers, result.LostRaces, result.Released);
            }
#pragma warning disable CA1031 // A failed run (e.g. Neon cold start) is retried on the next tick; it must not stop the host.
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
#pragma warning restore CA1031
            {
                LogFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo schedule: added {Bookings} bookings and {Answers} answers, {LostRaces} lost races, released {Released} demo player bookings")]
    private static partial void LogRefreshed(ILogger logger, int bookings, int answers, int lostRaces, int released);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo schedule refresh failed; will retry on the next tick")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
