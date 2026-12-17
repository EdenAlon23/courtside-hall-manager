using System.Globalization;
using System.Net;
using System.Text;

using Courtside.Core.Exceptions;
using Courtside.Services.Holidays;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Courtside.Services.Tests;

public sealed class HebcalHolidayServiceTests
{
    private const string December2026 = """
        {"items":[
          {"title":"Chanukah: 1 Candle","date":"2026-12-04","category":"holiday","subcat":"major","hebrew":"חנוכה: א׳ נר"},
          {"title":"Chanukah: 8th Day","date":"2026-12-12","category":"holiday","subcat":"major","hebrew":"חנוכה: יום ח׳"},
          {"title":"Parashat Vayeshev","date":"2026-12-05","category":"parashat","hebrew":"פרשת וישב"},
          {"title":"Rosh Chodesh Tevet","date":"2026-12-10","category":"roshchodesh","hebrew":"ראש חודש טבת"}
        ]}
        """;

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(respond(request));
        }
    }

    private static (HebcalHolidayService Service, StubHandler Handler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://www.hebcal.com/") };
        var service = new HebcalHolidayService(http, new MemoryCache(new MemoryCacheOptions()), NullLogger<HebcalHolidayService>.Instance);
        return (service, handler);
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Get_ReturnsOnlyHolidaysInRange_InHebrew()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("he");
        var (service, _) = Create(_ => Json(December2026));

        var result = await service.GetAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10), CancellationToken.None);

        var holiday = Assert.Single(result);
        Assert.Equal(new DateOnly(2026, 12, 4), holiday.Date);
        Assert.Equal("חנוכה: א׳ נר", holiday.Title);
    }

    [Fact]
    public async Task Get_InEnglish_ReturnsEnglishTitles()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var (service, _) = Create(_ => Json(December2026));

        var result = await service.GetAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10), CancellationToken.None);

        Assert.Equal("Chanukah: 1 Candle", Assert.Single(result).Title);
    }

    [Fact]
    public async Task Get_CachesPerMonth_AndAsksForIsraeliSchedule()
    {
        string? query = null;
        var (service, handler) = Create(r =>
        {
            query = r.RequestUri!.Query;
            return Json(December2026);
        });

        await service.GetAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), CancellationToken.None);
        await service.GetAsync(new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 20), CancellationToken.None);

        Assert.Equal(1, handler.Calls);
        Assert.Contains("i=on", query, StringComparison.Ordinal);
        Assert.Contains("lg=s", query, StringComparison.Ordinal);
        Assert.Contains("start=2026-12-01", query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Get_WhenHebcalFails_ReturnsEmptyInsteadOfThrowing()
    {
        var (service, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var result = await service.GetAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task Get_RejectsTooLongRange()
    {
        var (service, handler) = Create(_ => Json(December2026));

        await Assert.ThrowsAsync<RequestValidationException>(() =>
            service.GetAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), CancellationToken.None));
        Assert.Equal(0, handler.Calls);
    }
}
