using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Courtside.Api.IntegrationTests;

/// <summary>Validation messages follow the UI language the frontend sends in Accept-Language.</summary>
[Collection(nameof(ApiTestGroup))]
public sealed class LocalizationTests(CourtsideApiFactory factory)
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private async Task<Dictionary<string, string[]>> RegisterInvalidAsync(string? language)
    {
        var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/register")
        {
            Content = JsonContent.Create(new { fullName = "", email = "x@example.com", password = "password1234", phone = "123" }),
        };
        if (language is not null)
        {
            request.Headers.AcceptLanguage.ParseAdd(language);
        }

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("errors").Deserialize<Dictionary<string, string[]>>(Web)!;
    }

    [Fact]
    public async Task Hebrew_IsTheDefault_ForBuiltInAndCustomMessages()
    {
        var errors = await RegisterInvalidAsync(null);

        Assert.Contains(errors["phone"], m => m.Contains("מספר ישראלי", StringComparison.Ordinal));
        Assert.Contains(errors["fullName"], m => m.Any(c => c is >= 'א' and <= 'ת'));
    }

    [Fact]
    public async Task English_WhenTheUiAsksForIt()
    {
        var errors = await RegisterInvalidAsync("en");

        Assert.Contains("Phone must be a valid Israeli number.", errors["phone"]);
        Assert.DoesNotContain(errors["fullName"], m => m.Any(c => c is >= 'א' and <= 'ת'));
    }
}
