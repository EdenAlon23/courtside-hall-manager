using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Security;
using Courtside.Core.Enums;
using Courtside.Services.Auth;
using Courtside.Services.Bookings;
using Courtside.Services.Courts;
using Courtside.Services.Events;
using Courtside.Services.Messaging;
using Courtside.Services.Security;
using Courtside.Services.Teams;
using Courtside.Services.Time;
using Courtside.Services.Users;

using FluentValidation;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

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
        services.AddScoped<IRosterService, RosterService>();
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<IMessagingService, MessagingService>();
        services.AddScoped<IOutboxProcessor, OutboxProcessor>();

        // Channel providers. The demo simulates SMS, WhatsApp and e-mail; real providers would be registered here instead.
        services.AddSingleton<INotificationSender, InAppNotificationSender>();
        foreach (var channel in new[] { NotificationChannel.Sms, NotificationChannel.WhatsApp, NotificationChannel.Email })
        {
            services.AddSingleton<INotificationSender>(sp =>
                new SimulatedNotificationSender(channel, sp.GetRequiredService<ILogger<SimulatedNotificationSender>>()));
        }
        return services;
    }
}
