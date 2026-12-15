using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Security;
using Courtside.Services.Auth;
using Courtside.Services.Bookings;
using Courtside.Services.Courts;
using Courtside.Services.Security;
using Courtside.Services.Teams;
using Courtside.Services.Time;
using Courtside.Services.Users;

using FluentValidation;

using Microsoft.Extensions.DependencyInjection;

namespace Courtside.Services;

public static class DependencyInjection
{
    /// <summary>Registers business services. Each layer owns its own registrations (Composition Root stays thin).</summary>
    public static IServiceCollection AddCourtsideServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<IRefreshTokenFactory, RefreshTokenFactory>();
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ICourtService, CourtService>();
        services.AddScoped<IHallSettingsService, HallSettingsService>();
        services.AddScoped<ITeamService, TeamService>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IPaymentService, PaymentService>();
        return services;
    }
}
