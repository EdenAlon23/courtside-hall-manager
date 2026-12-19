using Courtside.Services.Validation;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Courtside.Api.Infrastructure.Auth;

/// <summary>Claim set on access tokens of the public demo logins (admin/coach/player @courtside.demo).</summary>
internal static class DemoClaims
{
    public const string Type = "cs_demo";
}

/// <summary>
/// Blocks hall-wide admin changes (users, courts, hall settings) for the shared demo logins. Their passwords are
/// printed on the login page, so without this any visitor could deactivate accounts, promote themselves to Admin or
/// close the hall for everyone. Bookings, teams and messages stay writable so the demo is still worth trying.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
internal sealed class DemoReadOnlyAttribute : Attribute, IAsyncActionFilter
{
    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.User.HasClaim(DemoClaims.Type, "true"))
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = ServerText.Localize(ServerText.DemoReadOnly),
                Type = "https://courtside-hall-manager.vercel.app/problems/demo-read-only",
            })
            { StatusCode = StatusCodes.Status403Forbidden };
            return Task.CompletedTask;
        }

        return next();
    }
}
