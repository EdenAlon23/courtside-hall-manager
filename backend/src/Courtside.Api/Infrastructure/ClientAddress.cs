using System.Net;

namespace Courtside.Api.Infrastructure;

/// <summary>
/// The two addresses the rate limiter keys on, read from the raw request before UseForwardedHeaders rewrites it.
/// <para>
/// Production path: browser → Vercel (rewrite /api) → Cloudflare in front of Render → Render proxy → app.
/// Vercel overwrites X-Forwarded-For with the visitor's IP, and Render/Cloudflare append their hops to the right,
/// so the leftmost entry is the visitor. A request that skips Vercel can put anything there, so the client key alone
/// is not trusted: <see cref="Edge"/> is the address of whoever actually opened the connection to Cloudflare
/// (CF-Connecting-IP, which Cloudflare always overwrites), and the limiter caps that too.
/// </para>
/// </summary>
internal sealed record ClientAddress(string Client, string Edge)
{
    private const string ItemKey = "courtside.client-address";

    public static ClientAddress Of(HttpContext context) =>
        context.Items.TryGetValue(ItemKey, out var value) && value is ClientAddress address
            ? address
            : Resolve(context);

    /// <summary>Middleware: capture the addresses before any header rewriting.</summary>
    public static Task CaptureAsync(HttpContext context, RequestDelegate next)
    {
        context.Items[ItemKey] = Resolve(context);
        return next(context);
    }

    private static ClientAddress Resolve(HttpContext context)
    {
        var peer = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var edge = FirstIp(context.Request.Headers["CF-Connecting-IP"].ToString())
            ?? FirstIp(context.Request.Headers["True-Client-IP"].ToString())
            ?? peer;
        var client = FirstIp(context.Request.Headers["X-Forwarded-For"].ToString()) ?? edge;
        return new ClientAddress(client, edge);
    }

    private static string? FirstIp(string header)
    {
        if (string.IsNullOrWhiteSpace(header))
        {
            return null;
        }

        var first = header.Split(',', 2)[0].Trim();
        return IPAddress.TryParse(first, out var ip) ? ip.ToString() : null;
    }
}
