using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Courtside.Api.IntegrationTests;

/// <summary>The demo passwords are public, so a demo login must neither see who a real person is nor touch their bookings.</summary>
[Collection(nameof(ApiTestGroup))]
public sealed class DemoPrivacyEndpointsTests(CourtsideApiFactory factory)
{
    private const string Bookings = "/api/v1/bookings";
    private const string Refused = "The demo account can't change bookings made by other people.";

    private static readonly string[] PersonalTexts = ["name", "notes", "reason", "ref"];

    /// <summary>A real person's booking, with a marker in every text that could give them away.</summary>
    private sealed record Guest(string Marker, Guid UserId, Guid CourtId, Guid BookingId);

    private async Task<T> InDbAsync<T>(Func<CourtsideDbContext, Task<T>> work)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var result = await work(db);
        await db.SaveChangesAsync();
        return result;
    }

    private Task<Guest> GuestBookingAsync(
        DateTimeOffset start, BookingStatus status = BookingStatus.Confirmed, bool isLate = false, string? team = null) => InDbAsync(async db =>
    {
        var now = DateTimeOffset.UtcNow;
        var marker = $"Real{Guid.NewGuid():N}"[..16];
        var user = new User { Id = Guid.CreateVersion7(), FullName = $"{marker} name", Email = $"{marker}@example.test", PasswordHash = "x", Role = UserRole.Player, CreatedAt = now, UpdatedAt = now };
        var court = new Court { Id = Guid.CreateVersion7(), Name = $"D-{Guid.NewGuid():N}"[..14], HourlyRate = 100m, SortOrder = 900, CreatedAt = now, UpdatedAt = now };
        var booking = new Booking
        {
            Id = Guid.CreateVersion7(),
            CourtId = court.Id,
            TeamId = team is null ? null : await db.Teams.Where(t => t.Name == team).Select(t => t.Id).SingleAsync(),
            BookedByUserId = user.Id,
            StartUtc = start,
            EndUtc = start.AddHours(1),
            Status = status,
            IsLateCancellation = isLate,
            Price = 100m,
            Notes = $"{marker} notes",
            CancellationReason = $"{marker} reason",
            CreatedAt = now,
            UpdatedAt = now,
        };
        booking.Payments.Add(new Payment { Id = Guid.CreateVersion7(), Amount = 10m, Method = PaymentMethod.Bit, PaidAt = now, RecordedByUserId = user.Id, Reference = $"{marker} ref" });
        db.AddRange(user, court, booking);
        return new Guest(marker, user.Id, court.Id, booking.Id);
    });

    private static async Task<string> GetTextAsync(HttpClient client, string url, string language = "he")
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.AcceptLanguage.ParseAdd(language);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    private static string ListUrl(DateTimeOffset around) =>
        string.Create(CultureInfo.InvariantCulture, $"{Bookings}?from={around.AddHours(-3).UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}&to={around.AddHours(3).UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}");

    private static JsonElement Row(string json, string key, Guid id) =>
        JsonDocument.Parse(json).RootElement is var root && root.ValueKind == JsonValueKind.Array
            ? root.EnumerateArray().Single(r => r.GetProperty(key).GetGuid() == id)
            : root.GetProperty(key == "id" ? "todayBookings" : "rows").EnumerateArray().Single(r => r.GetProperty(key).GetGuid() == id);

    private static object Move(Guid courtId, DateTime start) =>
        new { courtId, startLocal = start.ToString("s", CultureInfo.InvariantCulture), durationMinutes = 60, notes = "n" };

    [Theory]
    [InlineData("he", "אורח")]
    [InlineData("en", "Guest")]
    public async Task DemoAdmin_SeesAGuest_InTheListAndTheDetails(string language, string guestName)
    {
        var start = DateTimeOffset.UtcNow.AddDays(301);
        var guest = await GuestBookingAsync(start);
        var demo = await factory.LoginAsDemoAsync("Admin");

        var list = await GetTextAsync(demo, ListUrl(start), language);
        var details = await GetTextAsync(demo, $"{Bookings}/{guest.BookingId}", language);

        foreach (var (text, row) in new[] { (list, Row(list, "id", guest.BookingId)), (details, JsonDocument.Parse(details).RootElement.GetProperty("booking")) })
        {
            Assert.DoesNotContain(guest.Marker, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(guest.UserId.ToString(), text, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(guestName, row.GetProperty("bookedByName").GetString());
            Assert.Equal(Guid.Empty, row.GetProperty("bookedByUserId").GetGuid());
            Assert.Equal(JsonValueKind.Null, row.GetProperty("notes").ValueKind);
            Assert.Equal(JsonValueKind.Null, row.GetProperty("cancellationReason").ValueKind);
            Assert.False(row.GetProperty("canEdit").GetBoolean());
            Assert.Equal((guest.CourtId, "Confirmed", 100m, 10m),
                (row.GetProperty("courtId").GetGuid(), row.GetProperty("status").GetString(), row.GetProperty("price").GetDecimal(), row.GetProperty("paidAmount").GetDecimal()));
        }
    }

    [Fact]
    public async Task DemoAdmin_SeesNoPersonalText_OnTheOtherScreens_AndARealAdminStillDoes()
    {
        var hall = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");
        var noon = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, hall).Date.AddHours(12);
        var today = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(noon, hall), TimeSpan.Zero);
        var guest = await GuestBookingAsync(today);
        var late = await GuestBookingAsync(today.AddDays(3), BookingStatus.Cancelled, isLate: true);
        var demo = await factory.LoginAsDemoAsync("Admin");
        var admin = await factory.LoginAsAsync("Admin");
        var day = noon.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var home = await GetTextAsync(demo, "/api/v1/me/home");
        var debts = await GetTextAsync(demo, "/api/v1/reports/outstanding-payments");
        var utilization = await GetTextAsync(demo, $"/api/v1/reports/utilization?from={day}&to={day}");

        Assert.All(new[] { home, debts, utilization }, text =>
        {
            Assert.DoesNotContain(guest.Marker, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(late.Marker, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(guest.UserId.ToString(), text, StringComparison.OrdinalIgnoreCase);
        });
        Assert.Equal("אורח", Row(home, "id", guest.BookingId).GetProperty("bookedByName").GetString());
        Assert.Equal("אורח", Row(debts, "bookingId", late.BookingId).GetProperty("bookedByName").GetString());
        Assert.Equal(90m, Row(debts, "bookingId", late.BookingId).GetProperty("outstanding").GetDecimal());
        Assert.Contains($"{guest.Marker} name", await GetTextAsync(admin, "/api/v1/me/home"), StringComparison.Ordinal);
        Assert.Contains($"{late.Marker} name", await GetTextAsync(admin, "/api/v1/reports/outstanding-payments"), StringComparison.Ordinal);
        var real = await GetTextAsync(admin, $"{Bookings}/{guest.BookingId}");
        Assert.All(PersonalTexts, text => Assert.Contains($"{guest.Marker} {text}", real, StringComparison.Ordinal));
        // The other two places that hold names are closed to the demo altogether.
        Assert.Equal(HttpStatusCode.Forbidden, (await demo.GetAsync(new Uri("/api/v1/audit", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await demo.GetAsync(new Uri("/api/v1/users", UriKind.Relative))).StatusCode);
    }

    [Theory]
    [InlineData("he")]
    [InlineData("en")]
    public async Task DemoAdmin_CannotChangeAGuestsBooking(string language)
    {
        var start = DateTimeOffset.UtcNow.AddDays(302);
        var confirmed = await GuestBookingAsync(start);
        var pending = await GuestBookingAsync(start, BookingStatus.Pending);
        var demo = await factory.LoginAsDemoAsync("Admin");
        demo.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        var responses = new[]
        {
            await demo.PatchAsJsonAsync($"{Bookings}/{confirmed.BookingId}", Move(confirmed.CourtId, DateTime.UtcNow.Date.AddDays(303).AddHours(10))),
            await demo.PostAsJsonAsync($"{Bookings}/{confirmed.BookingId}/cancel", new { reason = "x" }),
            await demo.PostAsJsonAsync($"{Bookings}/{confirmed.BookingId}/payments", new { amount = 5m, method = "Cash" }),
            await demo.PostAsync(new Uri($"{Bookings}/{pending.BookingId}/approve", UriKind.Relative), null),
            await demo.PostAsJsonAsync($"{Bookings}/{pending.BookingId}/reject", new { reason = "x" }),
        };

        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            var title = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString()!;
            if (language == "en")
            {
                Assert.Equal(Refused, title);
            }
            else
            {
                Assert.DoesNotMatch("[A-Za-z]", title);
            }
        }
        foreach (var (guest, status) in new[] { (confirmed, BookingStatus.Confirmed), (pending, BookingStatus.Pending) })
        {
            var stored = await InDbAsync(db => db.Bookings.AsNoTracking().Include(b => b.Payments).SingleAsync(b => b.Id == guest.BookingId));
            Assert.Equal((status, $"{guest.Marker} notes", 1), (stored.Status, stored.Notes, stored.Payments.Count));
        }
    }

    /// <summary>A real admin can book for a demo team: the demo coach sees that the court is taken, not by whom.</summary>
    [Fact]
    public async Task DemoCoach_SeesAGuest_OnTheirTeamsBookingMadeByARealPerson()
    {
        var start = DateTimeOffset.UtcNow.AddDays(304);
        var guest = await GuestBookingAsync(start, team: "הפועל נוער (דמו)");
        var coach = await factory.LoginAsDemoAsync("Coach");

        var list = await GetTextAsync(coach, ListUrl(start));
        var cancel = await coach.PostAsJsonAsync($"{Bookings}/{guest.BookingId}/cancel", new { reason = "x" });

        Assert.Equal("אורח", Row(list, "id", guest.BookingId).GetProperty("bookedByName").GetString());
        Assert.DoesNotContain(guest.Marker, list, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.Forbidden, cancel.StatusCode);
    }

    /// <summary>The steps of .github/workflows/live-smoke.yml, for every demo login; the demo admin also sees and manages the others' bookings.</summary>
    [Theory]
    [InlineData("Coach")]
    [InlineData("Player")]
    [InlineData("Admin")]
    public async Task DemoAccounts_KeepWorkingOnDemoBookings(string role)
    {
        var client = await factory.LoginAsDemoAsync(role);
        var demoAdmin = await factory.LoginAsDemoAsync("Admin");
        var courtId = await InDbAsync(db =>
        {
            var now = DateTimeOffset.UtcNow;
            var court = new Court { Id = Guid.CreateVersion7(), Name = $"D-{Guid.NewGuid():N}"[..14], HourlyRate = 100m, SortOrder = 900, CreatedAt = now, UpdatedAt = now };
            db.Courts.Add(court);
            return Task.FromResult(court.Id);
        });
        var start = DateTime.UtcNow.Date.AddDays(305).AddHours(10);

        var create = await client.PostAsJsonAsync(Bookings, Move(courtId, start));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var seen = JsonDocument.Parse(await GetTextAsync(demoAdmin, $"{Bookings}/{id}")).RootElement.GetProperty("booking");
        var move = await client.PatchAsJsonAsync($"{Bookings}/{id}", Move(courtId, start.AddHours(2)));
        var pay = await demoAdmin.PostAsJsonAsync($"{Bookings}/{id}/payments", new { amount = 5m, method = "Cash" });
        var cancel = await client.PostAsJsonAsync($"{Bookings}/{id}/cancel", new { reason = "live smoke test" });

        Assert.Contains("(דמו)", seen.GetProperty("bookedByName").GetString(), StringComparison.Ordinal);
        Assert.Equal(("n", true), (seen.GetProperty("notes").GetString(), seen.GetProperty("canEdit").GetBoolean()));
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Created, HttpStatusCode.OK), (move.StatusCode, pay.StatusCode, cancel.StatusCode));
        Assert.Equal("live smoke test", (await cancel.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cancellationReason").GetString());
    }
}
