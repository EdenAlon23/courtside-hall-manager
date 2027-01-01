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

    private static async Task<string> FirstErrorAsync(HttpClient client, HttpMethod method, string url, string key, string language, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.AcceptLanguage.ParseAdd(language);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").GetProperty(key)[0].GetString()!;
    }

    [Fact]
    public async Task BookingListRange_ErrorFollowsTheLanguage()
    {
        var admin = await factory.LoginAsAsync("Admin");
        const string url = "/api/v1/bookings?from=2027-01-01T00:00:00Z&to=2027-06-01T00:00:00Z";

        var hebrew = await FirstErrorAsync(admin, HttpMethod.Get, url, "to", "he");

        Assert.DoesNotMatch("[A-Za-z{}]", hebrew);
        Assert.Contains("62", hebrew, StringComparison.Ordinal);
        Assert.Equal("'to' must be after 'from' and the range can be at most 62 days.", await FirstErrorAsync(admin, HttpMethod.Get, url, "to", "en"));
    }

    [Fact]
    public async Task PaymentAboveTheBalance_ErrorFollowsTheLanguage()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var court = await (await admin.PostAsJsonAsync("/api/v1/courts",
            new { name = $"L-{Guid.NewGuid():N}"[..14], hourlyRate = 100m, isActive = true, sortOrder = 900 })).Content.ReadFromJsonAsync<JsonElement>();
        var start = DateTime.UtcNow.Date.AddDays(290).AddHours(10);
        var booking = await (await admin.PostAsJsonAsync("/api/v1/bookings",
            new { courtId = court.GetProperty("id").GetGuid(), startLocal = start.ToString("s"), durationMinutes = 60 })).Content.ReadFromJsonAsync<JsonElement>();
        var url = $"/api/v1/bookings/{booking.GetProperty("id").GetGuid()}/payments";
        var tooMuch = new { amount = 150m, method = "Cash" };

        var hebrew = await FirstErrorAsync(admin, HttpMethod.Post, url, "amount", "he", tooMuch);

        Assert.DoesNotMatch("[A-Za-z{}]", hebrew);
        Assert.Contains("100.00", hebrew, StringComparison.Ordinal);
        Assert.Equal("Amount exceeds the outstanding balance (100.00).", await FirstErrorAsync(admin, HttpMethod.Post, url, "amount", "en", tooMuch));
    }
}
