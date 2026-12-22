using System.Security.Claims;

using Courtside.Core.Abstractions;

using Microsoft.IdentityModel.JsonWebTokens;

namespace Courtside.Api.Infrastructure;

/// <summary>The audit trail's view of the current request: the signed-in user (if any) and the visitor's address.</summary>
internal sealed class HttpRequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    public Guid? UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : null;

    // The same client address the rate limiter uses (leftmost X-Forwarded-For set by Vercel), read before header rewriting.
    public string? IpAddress => accessor.HttpContext is { } context ? ClientAddress.Of(context).Client : null;
}
