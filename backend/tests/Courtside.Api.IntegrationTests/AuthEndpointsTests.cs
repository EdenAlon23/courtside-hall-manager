using System.Net;
using System.Net.Http.Json;

using static Courtside.Api.IntegrationTests.TestHelpers;

namespace Courtside.Api.IntegrationTests;

[Collection(nameof(ApiTestGroup))]
public sealed class AuthEndpointsTests(CourtsideApiFactory factory)
{
    [Fact]
    public async Task Register_CreatesPlayer_AndSetsSecureRefreshCookie()
    {
        var client = factory.CreateClient();
        var email = $"new{Guid.NewGuid():N}@example.com";

        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "שחקן חדש", email, password = "Strong-Pass-2026", phone = "050-111-2233", acceptedPrivacyPolicy = true });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AuthBody>();
        Assert.Equal("Player", body!.User.Role);
        Assert.Equal("+972501112233", body.User.Phone);
        Assert.False(string.IsNullOrEmpty(body.AccessToken));

        var cookie = GetRefreshCookie(response);
        Assert.NotNull(cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/v1/auth", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Register_DuplicateEmail_CaseInsensitive_Returns409()
    {
        var client = factory.CreateClient();

        var email = $"dup{Guid.NewGuid():N}@example.test";

        var first = await client.PostAsJsonAsync("/api/v1/auth/register", new { fullName = "Dup", email, password = "Strong-Pass-2026", acceptedPrivacyPolicy = true });
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "Dup", email = email.ToUpperInvariant(), password = "Strong-Pass-2026", acceptedPrivacyPolicy = true });

        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.Conflict), (first.StatusCode, response.StatusCode));
    }

    /// <summary>Whoever has such an address counts as a demo account, and that is decided by the seeder alone. An existing one gets the same answer.</summary>
    [Theory]
    [InlineData("new@courtside.demo", "en")]
    [InlineData("New@Courtside.DEMO ", "he")]
    [InlineData("admin@courtside.demo", "en")]
    public async Task Register_WithADemoAddress_Returns400OnEmail(string email, string language)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "Fake demo", email, password = "Strong-Pass-2026", acceptedPrivacyPolicy = true });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var message = (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("errors").GetProperty("email")[0].GetString();
        Assert.Equal(language == "en" ? "This e-mail address can't be used to sign up." : "אי אפשר להירשם עם כתובת האימייל הזאת.", message);
    }

    [Fact]
    public async Task Register_WeakPassword_Returns400WithFieldError()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "Weak", email = "weak@example.com", password = "short" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("password", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_WrongPassword_And_UnknownEmail_ReturnSameGeneric401()
    {
        var client = factory.CreateClient();

        var wrong = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "coach@courtside.demo", password = "Wrong-Password-1" });
        var unknown = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "nobody@courtside.demo", password = "Wrong-Password-1" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        var wrongBody = await wrong.Content.ReadFromJsonAsync<ProblemBody>();
        var unknownBody = await unknown.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal(wrongBody!.Title, unknownBody!.Title);
    }

    [Fact]
    public async Task Refresh_RotatesToken_AndReusingOldTokenRevokesSession()
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var (email, password) = Demo("Player");
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        var firstCookie = CookieValue(GetRefreshCookie(login)!);

        var refresh1 = await SendRefreshAsync(client, firstCookie);
        Assert.Equal(HttpStatusCode.OK, refresh1.StatusCode);
        var secondCookie = CookieValue(GetRefreshCookie(refresh1)!);
        Assert.NotEqual(firstCookie, secondCookie);

        // Replaying the first (already rotated) token, after the short grace for racing tabs, is treated as theft...
        await Task.Delay(TimeSpan.FromSeconds(2.5));
        var replay = await SendRefreshAsync(client, firstCookie);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        // ...and the legitimate newer token is revoked too.
        var afterReplay = await SendRefreshAsync(client, secondCookie);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReplay.StatusCode);
    }

    [Fact]
    public async Task Refresh_FromUntrustedOrigin_Returns403()
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        request.Headers.Add("Origin", "https://evil.example");
        request.Headers.Add("Cookie", "cs_refresh=anything");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401_WithToken_ReturnsProfile()
    {
        var anonymous = await factory.CreateClient().GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var coach = await factory.LoginAsAsync("Coach");
        var me = await coach.GetFromJsonAsync<UserBody>(new Uri("/api/v1/auth/me", UriKind.Relative));
        Assert.Equal("coach@courtside.demo", me!.Email);
        Assert.Equal("Coach", me.Role);
    }

    private static Task<HttpResponseMessage> SendRefreshAsync(HttpClient client, string cookie)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        request.Headers.Add("Cookie", cookie);
        request.Headers.Add("Origin", CourtsideApiFactory.AllowedOrigin);
        return client.SendAsync(request);
    }

    private sealed record ProblemBody(string Title);
}
