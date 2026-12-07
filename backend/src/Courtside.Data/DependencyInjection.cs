using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Courtside.Data;

public static class DependencyInjection
{
    public static IServiceCollection AddCourtsideData(this IServiceCollection services, string? connectionString)
    {
        services.AddDbContext<CourtsideDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
            {
                // Supabase/Render can drop idle connections; retry transient failures instead of failing the request.
                npgsql.EnableRetryOnFailure(maxRetryCount: 3);
                npgsql.MigrationsAssembly(typeof(CourtsideDbContext).Assembly.FullName);
            }));
        return services;
    }
}
