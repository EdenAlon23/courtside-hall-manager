using Courtside.Data.Persistence;
using Courtside.Data.Seed;

using Microsoft.EntityFrameworkCore;

namespace Courtside.Api.Infrastructure;

internal static partial class DatabaseStartupExtensions
{
    /// <summary>
    /// Demo hosting has no separate release step, so migrations can run at startup (Database:MigrateOnStartup).
    /// Demo data is seeded only when Demo:Enabled is true.
    /// </summary>
    public static async Task PrepareDatabaseAsync(this WebApplication app)
    {
        var migrate = app.Configuration.GetValue("Database:MigrateOnStartup", false);
        var seed = app.Configuration.GetValue("Demo:Enabled", false);
        if (!migrate && !seed)
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseStartup");
        if (migrate)
        {
            await scope.ServiceProvider.GetRequiredService<CourtsideDbContext>().Database.MigrateAsync();
            LogMigrated(logger);
        }
        if (seed)
        {
            await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync(CancellationToken.None);
            LogSeeded(logger);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database migrations applied")]
    private static partial void LogMigrated(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data seeded")]
    private static partial void LogSeeded(ILogger logger);
}
