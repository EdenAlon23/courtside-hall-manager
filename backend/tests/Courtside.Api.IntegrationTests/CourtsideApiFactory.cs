using Courtside.Core.Dtos;
using Courtside.Data.Persistence;
using Courtside.Services.Nba;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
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
        builder.UseSetting("RateLimiting:EdgePermitPerMinute", "100000");
        builder.UseSetting("RateLimiting:EdgeAuthPermitPerMinute", "100000");
        // Tests run the outbox deterministically through IOutboxProcessor instead of a timer.
        builder.UseSetting("Messaging:OutboxWorkerEnabled", "false");
        builder.UseSetting("Privacy:RetentionWorkerEnabled", "false");
        // The rolling demo schedule would fill the courts under the other tests; its own tests call the service directly.
        builder.UseSetting("Demo:RollingScheduleEnabled", "false");
        // A fixed NBA league instead of ESPN, so the twins tests are deterministic and offline.
        builder.ConfigureTestServices(services => services.AddSingleton<INbaDataService, FakeNbaDataService>());
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public const string HallAdminEmail = "hall-admin@courtside.test";
    public const string HallAdminPassword = "Hall!Admin2026x";
    private readonly SemaphoreSlim _adminGate = new(1, 1);
    private bool _adminCreated;

    /// <summary>A real admin account (not a shared demo login), inserted straight into the database once per factory.</summary>
    public async Task<(string Email, string Password)> EnsureHallAdminAsync()
    {
        await _adminGate.WaitAsync();
        try
        {
            if (!_adminCreated)
            {
                await using var scope = Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
                if (!await db.Users.AnyAsync(u => u.Email == HallAdminEmail))
                {
                    var hasher = scope.ServiceProvider.GetRequiredService<Core.Abstractions.Security.IPasswordHasher>();
                    var now = DateTimeOffset.UtcNow;
                    db.Users.Add(new Core.Entities.User
                    {
                        Id = Guid.CreateVersion7(),
                        FullName = "Hall Admin",
                        Email = HallAdminEmail,
                        PasswordHash = hasher.Hash(HallAdminPassword),
                        Role = Core.Enums.UserRole.Admin,
                        CreatedAt = now,
                        UpdatedAt = now,
                    });
                    await db.SaveChangesAsync();
                }
                _adminCreated = true;
            }
        }
        finally
        {
            _adminGate.Release();
        }

        return (HallAdminEmail, HallAdminPassword);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<CourtsideDbContext>().Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
    }
}

/// <summary>A small synthetic league: a few clear archetypes plus filler, enough for z-scores to be meaningful.</summary>
internal sealed class FakeNbaDataService : INbaDataService
{
    private static readonly NbaSnapshot Snapshot = Build();

    public Task<NbaSnapshot?> GetSnapshotAsync(CancellationToken ct) => Task.FromResult<NbaSnapshot?>(Snapshot);

    public Task<NbaScoreboardDto> GetScoreboardAsync(CancellationToken ct) =>
        Task.FromResult(new NbaScoreboardDto(
            [new NbaGameDto("1", DateTimeOffset.UtcNow, "in", "Q3 5:12", new NbaScoreTeamDto("AAA", "Alphas", "#112233", 70, false),
                new NbaScoreTeamDto("BBB", "Betas", null, 66, false))],
            true,
            DateTimeOffset.UtcNow));

    public Task<NbaImage?> GetImageAsync(NbaImageKind kind, string key, CancellationToken ct) =>
        Task.FromResult(key == "1001" ? new NbaImage([0x89, 0x50, 0x4E, 0x47], "image/png") : null);

    private static NbaSnapshot Build()
    {
        var players = new List<NbaPlayer>();
        for (var i = 0; i < 40; i++)
        {
            var big = i % 4 == 0;
            var shooter = i % 4 == 1;
            var playmaker = i % 4 == 2;
            players.Add(new NbaPlayer(1000 + i, $"Player {i}", "AAA", "Alphas", big ? "C" : "G", new StatProfile(
                30, 30 + i % 5, 12 + i % 10, big ? 10 + i % 3 : 4 + i % 2, playmaker ? 8 + i % 3 : 2 + i % 2, 1 + i % 2 * 0.5, big ? 2 : 0.3,
                1.5 + i % 3 * 0.5, 10 + i % 4, shooter ? 7 : big ? 0.5 : 3, 3 + i % 3, 44 + i % 9, shooter ? 40 : 33 + i % 4, 75 + i % 12)));
        }
        var teams = Enumerable.Range(0, 8).Select(i => new NbaTeam($"{i}", $"T{i}", $"Team {i}", "#000000", $"{10 + i}-{10 - i}", new StatProfile(
            25, 48, 108 + i * 2, 42 + i, 24 + i % 4, 7 + i % 3, 4 + i % 2, 13 + i % 3, 88 + i, 34 + i * 2, 21 + i % 4, 45 + i, 35 + i % 3, 76 + i))).ToList();
        return new NbaSnapshot("2026-27", DateTimeOffset.UtcNow, players, teams);
    }
}
