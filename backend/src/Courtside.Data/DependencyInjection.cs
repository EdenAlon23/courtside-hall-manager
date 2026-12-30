using Courtside.Core.Abstractions.Repositories;
using Courtside.Data.Persistence;
using Courtside.Data.Repositories;
using Courtside.Data.Seed;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Courtside.Data;

public static class DependencyInjection
{
    public static IServiceCollection AddCourtsideData(this IServiceCollection services, string? connectionString)
    {
        services.AddDbContext<CourtsideDbContext>(options =>
            options.UseNpgsql(Unquote(connectionString), npgsql =>
            {
                // Neon/Render can drop idle connections; retry transient failures instead of failing the request.
                npgsql.EnableRetryOnFailure(maxRetryCount: 3);
                npgsql.MigrationsAssembly(typeof(CourtsideDbContext).Assembly.FullName);
            }));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<ICourtRepository, CourtRepository>();
        services.AddScoped<IHallSettingsRepository, HallSettingsRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IPlayerRepository, PlayerRepository>();
        services.AddScoped<ITeamEventRepository, TeamEventRepository>();
        services.AddScoped<IMessageRepository, MessageRepository>();
        services.AddScoped<IAiUsageRepository, AiUsageRepository>();
        services.AddScoped<IGameRepository, GameRepository>();
        services.AddScoped<IPrivacyRepository, PrivacyRepository>();
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<DemoDataSeeder>();
        services.AddScoped<DemoScheduleRefresher>();
        return services;
    }

    /// <summary>
    /// Neon's "Copy snippet" wraps the .NET connection string in double quotes. Pasted as is into a hosting
    /// dashboard, they become part of the value and Npgsql refuses to start.
    /// </summary>
    public static string? Unquote(string? connectionString)
    {
        var value = connectionString?.Trim();
        return value is ['"', .. var inner, '"'] ? inner.Trim() : value;
    }
}
