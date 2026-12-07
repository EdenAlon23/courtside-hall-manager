using Courtside.Core.Abstractions;
using Courtside.Services.Time;

using Microsoft.Extensions.DependencyInjection;

namespace Courtside.Services;

public static class DependencyInjection
{
    /// <summary>Registers business services. Each layer owns its own registrations (Composition Root stays thin).</summary>
    public static IServiceCollection AddCourtsideServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();
        return services;
    }
}
