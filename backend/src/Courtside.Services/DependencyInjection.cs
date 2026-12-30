using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Security;
using Courtside.Core.Enums;
using Courtside.Services.Ai;
using Courtside.Services.Audit;
using Courtside.Services.Auth;
using Courtside.Services.Bookings;
using Courtside.Services.Courts;
using Courtside.Services.Events;
using Courtside.Services.Holidays;
using Courtside.Services.Home;
using Courtside.Services.Messaging;
using Courtside.Services.Nba;
using Courtside.Services.Privacy;
using Courtside.Services.Reports;
using Courtside.Services.Security;
using Courtside.Services.Stats;
using Courtside.Services.Teams;
using Courtside.Services.Time;
using Courtside.Services.Users;

using FluentValidation;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Courtside.Services;

public static class DependencyInjection
{
    /// <summary>Registers business services. Each layer owns its own registrations (Composition Root stays thin).</summary>
    public static IServiceCollection AddCourtsideServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IBookingCalculator, BookingCalculator>();
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<IRefreshTokenFactory, RefreshTokenFactory>();
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ICourtService, CourtService>();
        services.AddScoped<IHallSettingsService, HallSettingsService>();
        services.AddScoped<ITeamService, TeamService>();
        services.AddScoped<ITeamImageService, TeamImageService>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IWeekAvailabilityService, WeekAvailabilityService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IUtilizationReportService, UtilizationReportService>();
        services.AddScoped<IRsvpReportService, RsvpReportService>();
        services.AddScoped<IHomeService, HomeService>();
        services.AddScoped<IRosterService, RosterService>();
        services.AddScoped<IRosterImportService, RosterImportService>();
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<IMessagingService, MessagingService>();
        services.AddScoped<IOutboxProcessor, OutboxProcessor>();
        services.AddScoped<IPrivacyService, PrivacyService>();
        services.AddScoped<IDataRetentionService, DataRetentionService>();
        services.AddScoped<IAuditTrail, AuditTrail>();
        services.AddScoped<IAuditService, AuditService>();
        // The API replaces this with the HTTP request's user and address; background jobs keep the empty one.
        services.TryAddScoped<IRequestContext, NoRequestContext>();

        // Free, keyless Hebcal API for holiday badges in the calendar. Short timeout: holidays are advisory.
        services.AddMemoryCache();
        services.AddHttpClient<IHolidayService, HebcalHolidayService>(c =>
        {
            c.BaseAddress = new Uri("https://www.hebcal.com/");
            c.Timeout = TimeSpan.FromSeconds(4);
        });

        // NBA season stats, scoreboard and images from ESPN's public JSON (no key). Cached in EspnNbaDataService.
        services.AddScoped<IStatsService, StatsService>();
        services.AddSingleton<INbaDataService, EspnNbaDataService>();
        services.AddHttpClient(EspnNbaDataService.HttpClientName, c =>
        {
            c.Timeout = TimeSpan.FromSeconds(8);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("Courtside/1.0");
        });

        // Channel providers. The demo simulates SMS, WhatsApp and e-mail; real providers would be registered here instead.
        services.AddSingleton<INotificationSender, InAppNotificationSender>();
        foreach (var channel in new[] { NotificationChannel.Sms, NotificationChannel.WhatsApp, NotificationChannel.Email })
        {
            services.AddSingleton<INotificationSender>(sp =>
                new SimulatedNotificationSender(channel, sp.GetRequiredService<ILogger<SimulatedNotificationSender>>()));
        }
        return services;
    }

    /// <summary>
    /// AI assistant (S4). With Ai:AnthropicApiKey set, Claude answers; without it, a rule-based parser keeps the feature
    /// working for the public demo and the tests. Either way the same service validates the output.
    /// </summary>
    public static IServiceCollection AddCourtsideAi(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(AiOptions.SectionName);
        services.Configure<AiOptions>(section);
        services.AddScoped<IAiService, AiService>();
        if (string.IsNullOrWhiteSpace(section[nameof(AiOptions.AnthropicApiKey)]))
        {
            services.AddSingleton<IAiAssistant, RuleBasedAiAssistant>();
        }
        else
        {
            services.AddSingleton<IAiAssistant, ClaudeAiAssistant>();
        }
        return services;
    }
}
