using System.Net.Http.Headers;
using System.Net.Http.Json;

using Courtside.Data.Seed;

namespace Courtside.Api.IntegrationTests;

internal static class TestHelpers
{
    public sealed record AuthBody(string AccessToken, DateTimeOffset AccessTokenExpiresAt, UserBody User);

    public sealed record UserBody(Guid Id, string FullName, string Email, string? Phone, string Role, bool IsActive);

    public static (string Email, string Password) Demo(string role) =>
        DemoDataSeeder.DemoUsers.Where(u => u.Role.ToString() == role).Select(u => (u.Email, u.Password)).Single();

    public static async Task<HttpClient> LoginAsAsync(this CourtsideApiFactory factory, string role)
    {
        var client = factory.CreateClient();
        var (email, password) = Demo(role);
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<AuthBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return client;
    }

    public static string? GetRefreshCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(v => v.StartsWith("cs_refresh=", StringComparison.Ordinal))
            : null;

    public static string CookieValue(string setCookie) => setCookie.Split(';')[0];
}
