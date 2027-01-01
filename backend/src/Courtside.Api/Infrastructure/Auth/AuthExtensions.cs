using System.Security.Claims;
using System.Text;

using Courtside.Core.Abstractions.Security;
using Courtside.Core.Dtos;
using Courtside.Core.Enums;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Courtside.Api.Infrastructure.Auth;

internal static class AuthExtensions
{
    public static IServiceCollection AddCourtsideAuth(this IServiceCollection services, IConfiguration configuration)
    {
        // ValidateOnStart: the app refuses to boot with a missing/short signing key instead of failing at first login.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey.PadRight(32))),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = JwtRegisteredClaimNames.Name,
                    RoleClaimType = ClaimTypes.Role,
                };
                // Access tokens live 15 minutes. Without this check a deactivated or demoted user would keep their
                // old rights until expiry. One indexed primary-key lookup per authenticated request (~2 ms).
                options.Events = new JwtBearerEvents { OnTokenValidated = RejectStaleAccountAsync };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Admin, p => p.RequireRole(nameof(Core.Enums.UserRole.Admin)))
            .AddPolicy(Policies.CoachOrAdmin, p => p.RequireRole(nameof(Core.Enums.UserRole.Admin), nameof(Core.Enums.UserRole.Coach)));

        return services;
    }

    private static async Task RejectStaleAccountAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;
        if (principal is null || !Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
        {
            context.Fail("Invalid subject.");
            return;
        }

        var users = context.HttpContext.RequestServices.GetRequiredService<Core.Abstractions.Repositories.IUserRepository>();
        var state = await users.GetAuthStateAsync(userId, context.HttpContext.RequestAborted);
        if (state is not { IsActive: true } current || current.Role.ToString() != principal.FindFirstValue(ClaimTypes.Role))
        {
            context.Fail("Account deactivated or role changed.");
        }
    }

    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? id
            : throw new InvalidOperationException("Authenticated principal has no valid 'sub' claim.");
}

internal static class CurrentUserExtensions
{
    public static CurrentUser ToCurrentUser(this ClaimsPrincipal principal) =>
        new(
            principal.GetUserId(),
            Enum.TryParse<UserRole>(principal.FindFirstValue(ClaimTypes.Role), out var role) ? role : UserRole.Player,
            principal.HasClaim(DemoClaims.Type, "true"));
}

public static class Policies
{
    public const string Admin = "Admin";
    public const string CoachOrAdmin = "CoachOrAdmin";
}
