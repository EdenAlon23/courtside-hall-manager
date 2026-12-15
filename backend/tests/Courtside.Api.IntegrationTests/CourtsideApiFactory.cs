using Courtside.Data.Persistence;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Courtside.Api.IntegrationTests;

/// <summary>
/// Boots the real API against a real PostgreSQL database (a fresh, uniquely named database per factory),
/// because exclusion constraints, ILIKE and unique indexes cannot be tested with an in-memory provider.
/// Server comes from COURTSIDE_TEST_DB (CI: a postgres service container; local: docker compose db).
/// </summary>
public sealed class CourtsideApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AllowedOrigin = "https://courtside.test";

    private readonly string _connectionString;
    private readonly string _databaseName = $"courtside_test_{Guid.NewGuid():N}";

    public CourtsideApiFactory()
    {
        var server = Environment.GetEnvironmentVariable("COURTSIDE_TEST_DB")
            ?? "Host=localhost;Port=5432;Username=courtside;Password=courtside_dev";
        _connectionString = new NpgsqlConnectionStringBuilder(server) { Database = _databaseName }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _connectionString);
        builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-0123456789abcdef");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Demo:Enabled", "true");
        // No key: the rule-based assistant answers, so AI tests are deterministic and never call the real API.
        builder.UseSetting("Ai:AnthropicApiKey", string.Empty);
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin);
        // Every test client shares one IP; the production limit (10/min) is covered by its own config default.
        builder.UseSetting("RateLimiting:AuthPermitPerMinute", "1000");
        builder.UseSetting("RateLimiting:GlobalPermitPerMinute", "100000");
        // Tests run the outbox deterministically through IOutboxProcessor instead of a timer.
        builder.UseSetting("Messaging:OutboxWorkerEnabled", "false");
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<CourtsideDbContext>().Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
    }
}
