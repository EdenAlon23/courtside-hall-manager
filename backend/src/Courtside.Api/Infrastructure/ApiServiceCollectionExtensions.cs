using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

using Courtside.Api.Infrastructure.Auth;
using Courtside.Data.Persistence;

using Microsoft.AspNetCore.HttpOverrides;

namespace Courtside.Api.Infrastructure;

internal static class ApiServiceCollectionExtensions
{
    public const string CorsPolicyName = "Frontend";
    public const string AuthRateLimitPolicy = "auth";

    public static IServiceCollection AddCourtsideApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers()
            .AddJsonOptions(o =>
            {
                o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                o.JsonSerializerOptions.Converters.Add(new NoNullCharacterStringConverter());
            });
        // Problem Details bodies (e.g. booking alternatives with their court area) are written with the HTTP JSON options,
        // not the MVC ones, so enums need the same string converter there.
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddCourtsideAuth(configuration);
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddHostedService<OutboxWorker>();
        services.AddHostedService<RetentionWorker>();
        services.AddHostedService<DemoScheduleWorker>();
        services.AddHttpContextAccessor();
        services.AddScoped<Courtside.Core.Abstractions.IRequestContext, HttpRequestContext>();

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new() { Title = "Courtside API", Version = "v1" });
            var xml = Path.Combine(AppContext.BaseDirectory, "Courtside.Api.xml");
            if (File.Exists(xml))
            {
                options.IncludeXmlComments(xml);
            }

            // "Authorize" button in Swagger UI: paste the accessToken from /auth/login.
            options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.OpenApiSecurityScheme
            {
                Type = Microsoft.OpenApi.SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
            });
            options.AddSecurityRequirement(document => new Microsoft.OpenApi.OpenApiSecurityRequirement
            {
                [new Microsoft.OpenApi.OpenApiSecuritySchemeReference("Bearer", document)] = [],
            });
        });

        // Liveness = process is up. Readiness = database reachable (also keeps the free Supabase project active).
        services.AddHealthChecks()
            .AddDbContextCheck<CourtsideDbContext>("database", tags: ["ready"]);

        // Strict CORS: an explicit allow-list from configuration, never AllowAnyOrigin.
        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options => options.AddPolicy(CorsPolicyName, policy => policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
            .AllowCredentials()));

        // Two keys per request (see ClientAddress): the visitor, and the connection that really reached the edge.
        // A visitor gets the per-client limits; a spoofed X-Forwarded-For only changes the client key, so the
        // per-edge caps (shared by everyone behind one Vercel egress IP, hence higher) still stop a flood.
        var globalPermitPerMinute = configuration.GetValue("RateLimiting:GlobalPermitPerMinute", 100);
        var authPermitPerMinute = configuration.GetValue("RateLimiting:AuthPermitPerMinute", 10);
        var edgePermitPerMinute = configuration.GetValue("RateLimiting:EdgePermitPerMinute", 1000);
        var edgeAuthPermitPerMinute = configuration.GetValue("RateLimiting:EdgeAuthPermitPerMinute", 100);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    PerMinute("client:" + ClientAddress.Of(context).Client, globalPermitPerMinute)),
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    PerMinute("edge:" + ClientAddress.Of(context).Edge, edgePermitPerMinute)),
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    context.Request.Path.StartsWithSegments("/api/v1/auth")
                        ? PerMinute("edge-auth:" + ClientAddress.Of(context).Edge, edgeAuthPermitPerMinute)
                        : RateLimitPartition.GetNoLimiter("not-auth")));

            // Login/register/refresh: tight per-visitor window to slow down credential stuffing.
            options.AddPolicy(AuthRateLimitPolicy, context =>
                PerMinute("auth:" + ClientAddress.Of(context).Client, authPermitPerMinute));
        });

        // Render terminates TLS at its proxy; trust X-Forwarded-* so HTTPS redirection and client IPs are correct.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddHsts(options =>
        {
            options.MaxAge = TimeSpan.FromDays(365);
            options.IncludeSubDomains = true;
        });

        return services;
    }

    private static RateLimitPartition<string> PerMinute(string key, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = TimeSpan.FromMinutes(1),
        });
}
