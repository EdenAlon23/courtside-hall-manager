using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc.Testing;

namespace Courtside.Api.IntegrationTests;

public sealed class ApiSmokeTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_ReturnsHealthy_WithoutTouchingDatabase()
    {
        var response = await _client.GetAsync(new Uri("/api/v1/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HealthBody>();
        Assert.Equal("Healthy", body?.Status);
    }

    [Fact]
    public async Task Meta_ReturnsApiName()
    {
        var meta = await _client.GetFromJsonAsync<MetaBody>(new Uri("/api/v1/meta", UriKind.Relative));

        Assert.Equal("Courtside API", meta?.Name);
    }

    [Fact]
    public async Task Responses_IncludeSecurityHeaders()
    {
        var response = await _client.GetAsync(new Uri("/api/v1/meta", UriKind.Relative));

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cors_RejectsUnknownOrigin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/v1/meta", UriKind.Relative));
        request.Headers.Add("Origin", "https://evil.example");

        var response = await _client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private sealed record HealthBody(string Status);

    private sealed record MetaBody(string Name);
}
