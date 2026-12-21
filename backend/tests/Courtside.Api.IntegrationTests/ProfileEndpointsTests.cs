using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using static Courtside.Api.IntegrationTests.TestHelpers;

namespace Courtside.Api.IntegrationTests;

[Collection(nameof(ApiTestGroup))]
public sealed class ProfileEndpointsTests(CourtsideApiFactory factory)
{
    [Fact]
    public async Task UpdateMe_ChangesNameAndNormalizesPhone()
    {
        var (client, _, _, _) = await RegisterAsync();

        var response = await client.PutAsJsonAsync("/api/v1/auth/me", new { fullName = "  עדן אלון  ", phone = "052-765-4321" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await client.GetFromJsonAsync<UserBody>(new Uri("/api/v1/auth/me", UriKind.Relative));
        Assert.Equal("עדן אלון", me!.FullName);
        Assert.Equal("+972527654321", me.Phone);
    }

    [Fact]
    public async Task UpdateMe_InvalidPhone_Returns400()
    {
        var (client, _, _, _) = await RegisterAsync();

        var response = await client.PutAsJsonAsync("/api/v1/auth/me", new { fullName = "Name", phone = "12" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("phone", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SharedDemoAccount_CannotBeChanged()
    {
        var coach = await factory.LoginAsAsync("Coach");

        var profile = await coach.PutAsJsonAsync("/api/v1/auth/me", new { fullName = "Hijacked", phone = (string?)null });
        var password = await coach.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = Demo("Coach").Password, newPassword = "Brand-New-Pass-2026" });

        Assert.Equal(HttpStatusCode.Forbidden, profile.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, password.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_WrongCurrent_Returns400OnThatField()
    {
        var (client, _, _, _) = await RegisterAsync();

        var response = await client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = "Not-My-Password-1", newPassword = "Brand-New-Pass-2026" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("currentPassword", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChangePassword_RevokesOtherSessions_AndOnlyTheNewPasswordWorks()
    {
        var (client, email, password, oldCookie) = await RegisterAsync();

        var response = await client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = password, newPassword = "Brand-New-Pass-2026" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var newCookie = GetRefreshCookie(response);
        Assert.NotNull(newCookie);

        // This browser's new cookie works; the session from before the change (e.g. another device) can no longer refresh.
        // (Order matters: replaying a revoked token is treated as theft and signs out every session, by design.)
        Assert.Equal(HttpStatusCode.OK, (await SendRefreshAsync(factory.CreateClient(), CookieValue(newCookie))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendRefreshAsync(factory.CreateClient(), oldCookie)).StatusCode);

        var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { email, password })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Brand-New-Pass-2026" })).StatusCode);
    }

    private async Task<(HttpClient Client, string Email, string Password, string RefreshCookie)> RegisterAsync()
    {
        var client = factory.CreateClient();
        var email = $"profile-{Guid.NewGuid():N}@courtside.test";
        const string password = "Original-Pass-2026";
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new { fullName = "Profile User", email, password, acceptedPrivacyPolicy = true });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<AuthBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return (client, email, password, CookieValue(GetRefreshCookie(response)!));
    }

    private static Task<HttpResponseMessage> SendRefreshAsync(HttpClient client, string cookie)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        request.Headers.Add("Cookie", cookie);
        request.Headers.Add("Origin", CourtsideApiFactory.AllowedOrigin);
        return client.SendAsync(request);
    }
}
