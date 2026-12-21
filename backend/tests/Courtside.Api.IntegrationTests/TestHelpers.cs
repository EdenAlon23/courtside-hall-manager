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

    /// <summary>
    /// Logs in as the given role. "Admin" is a real (non-demo) hall admin: the shared demo admin is read-only for
    /// users, courts and hall settings. Coach and Player are the seeded demo accounts (owners of the demo data).
    /// </summary>
    public static async Task<HttpClient> LoginAsAsync(this CourtsideApiFactory factory, string role)
    {
        if (role == "Admin")
        {
            var (adminEmail, adminPassword) = await factory.EnsureHallAdminAsync();
            return await StaffHelpers.LoginAsync(factory.CreateClient(), adminEmail, adminPassword);
        }

        return await factory.LoginAsDemoAsync(role);
    }

    /// <summary>Logs in with one of the public demo accounts (admin/coach/player @courtside.demo).</summary>
    public static async Task<HttpClient> LoginAsDemoAsync(this CourtsideApiFactory factory, string role)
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

internal static class StaffHelpers
{
    private sealed record PagedUsers(List<TestHelpers.UserBody> Items);

    /// <summary>Registers a fresh user and promotes them to Coach through the admin API (a second coach for ownership tests).</summary>
    public static async Task<HttpClient> NewCoachAsync(this CourtsideApiFactory factory)
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        return await LoginAsync(factory.CreateClient(), email, password);
    }

    /// <summary>Logs an existing account in on the given client (also works for a factory derived with WithWebHostBuilder).</summary>
    public static async Task<HttpClient> LoginAsync(HttpClient client, string email, string password)
    {
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<TestHelpers.AuthBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return client;
    }

    public static async Task<(string Email, string Password)> NewCoachCredentialsAsync(this CourtsideApiFactory factory)
    {
        var email = $"coach-{Guid.NewGuid():N}@courtside.test";
        const string password = "Another!Coach2026";
        var anonymous = factory.CreateClient();
        (await anonymous.PostAsJsonAsync("/api/v1/auth/register", new { fullName = "Second Coach", email, password, acceptedPrivacyPolicy = true })).EnsureSuccessStatusCode();

        var admin = await factory.LoginAsAsync("Admin");
        var users = await admin.GetFromJsonAsync<PagedUsers>(new Uri($"/api/v1/users?search={email}", UriKind.Relative));
        var id = users!.Items.Single().Id;
        (await admin.PatchAsJsonAsync($"/api/v1/users/{id}/role", new { role = "Coach" })).EnsureSuccessStatusCode();
        return (email, password);
    }
}
