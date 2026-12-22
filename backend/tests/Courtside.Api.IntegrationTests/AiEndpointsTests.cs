using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Hosting;

namespace Courtside.Api.IntegrationTests;

[Collection(nameof(ApiTestGroup))]
public sealed class AiEndpointsTests(CourtsideApiFactory factory)
{
    private sealed record QuotaBody(int Used, int Limit, bool IsLiveModel);

    private sealed record PreviewBody(Guid CourtId, string CourtName, decimal Price, string InitialStatus, bool IsAvailable, string StartLocal);

    private sealed record ProposalBody(
        bool IsComplete, string? ClarificationQuestion, Guid? CourtId, string? Date, string? StartTime, int? DurationMinutes,
        PreviewBody? Preview, List<string> Issues, QuotaBody Quota);

    private sealed record DraftBody(string? Subject, string Body, QuotaBody Quota);

    private sealed record TeamBody(Guid Id, string Name);

    /// <summary>A date ~10 weeks out, written the way a coach would ("20/2"), so seeded bookings never collide.</summary>
    private static (string Text, string Iso) FarDate(int extraDays = 0)
    {
        var day = DateTime.UtcNow.Date.AddDays(70 + extraDays);
        return (day.ToString("d/M", CultureInfo.InvariantCulture), day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Parse_ReturnsAValidatedProposalWithPrice_AndSavesNothing()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var (text, iso) = FarDate();

        var response = await coach.PostAsJsonAsync("/api/v1/ai/booking/parse", new { text = $"מגרש 3 ב-{text} ב-10:00 לשעתיים" });
        response.EnsureSuccessStatusCode();
        var proposal = (await response.Content.ReadFromJsonAsync<ProposalBody>())!;
        var bookings = await coach.GetFromJsonAsync<List<PreviewBody>>(new Uri(
            $"/api/v1/bookings?from={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(69).ToString("O"))}&to={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(72).ToString("O"))}",
            UriKind.Relative));

        Assert.True(proposal.IsComplete);
        Assert.Equal(iso, proposal.Date);
        Assert.Equal("10:00", proposal.StartTime);
        Assert.Equal(120, proposal.DurationMinutes);
        Assert.NotNull(proposal.Preview);
        Assert.Equal("מגרש 3", proposal.Preview.CourtName);
        Assert.True(proposal.Preview.Price > 0);
        Assert.True(proposal.Preview.IsAvailable);
        Assert.False(proposal.Quota.IsLiveModel);
        Assert.Empty(bookings!); // BR-08: the assistant only proposes
    }

    [Fact]
    public async Task Parse_ExplainsHallRules_AndAsksForMissingDetails()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var (text, _) = FarDate(1);

        var closed = await (await coach.PostAsJsonAsync("/api/v1/ai/booking/parse", new { text = $"מגרש 1 ב-{text} ב-22:30 לשעתיים" }))
            .Content.ReadFromJsonAsync<ProposalBody>();
        var vague = await (await coach.PostAsJsonAsync("/api/v1/ai/booking/parse", new { text = "מחר ב-20:00 לשעתיים" }))
            .Content.ReadFromJsonAsync<ProposalBody>();

        Assert.False(closed!.IsComplete);
        Assert.NotEmpty(closed.Issues);
        Assert.False(vague!.IsComplete);
        Assert.Null(vague.CourtId);
        Assert.Contains("מגרש", vague.ClarificationQuestion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Players_CannotUseTheAssistant_AndInputIsValidated()
    {
        var player = await factory.LoginAsAsync("Player");
        var coach = await factory.LoginAsAsync("Coach");

        var byPlayer = await player.PostAsJsonAsync("/api/v1/ai/booking/parse", new { text = "מחר ב-20:00 מגרש 1" });
        var tooLong = await coach.PostAsJsonAsync("/api/v1/ai/booking/parse", new { text = new string('א', 501) });

        Assert.Equal(HttpStatusCode.Forbidden, byPlayer.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task Draft_ForOwnTeam_ReturnsEditableText_ButNotForAnotherCoachsTeam()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var otherCoach = await factory.NewCoachAsync();
        var team = (await coach.GetFromJsonAsync<List<TeamBody>>(new Uri("/api/v1/teams", UriKind.Relative)))!.First();

        var draft = await coach.PostAsJsonAsync("/api/v1/ai/messages/draft", new { teamId = team.Id, intent = "האימון ביום חמישי עובר ל-21:00", tone = "Friendly" });
        var foreign = await otherCoach.PostAsJsonAsync("/api/v1/ai/messages/draft", new { teamId = team.Id, intent = "spam", tone = "Formal" });

        draft.EnsureSuccessStatusCode();
        Assert.Contains("21:00", (await draft.Content.ReadFromJsonAsync<DraftBody>())!.Body, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task DailyQuota_Returns429_OnceUsedUp()
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("Ai:DailyLimitPerUser", "2"));
        var coach = await StaffHelpers.LoginAsync(limited.CreateClient(), email, password);

        for (var i = 0; i < 2; i++)
        {
            (await coach.PostAsJsonAsync("/api/v1/ai/messages/draft", new { intent = "אימון מחר ב-18:00", tone = "Friendly" })).EnsureSuccessStatusCode();
        }
        var third = await coach.PostAsJsonAsync("/api/v1/ai/messages/draft", new { intent = "אימון מחר ב-18:00", tone = "Friendly" });
        var quota = await coach.GetFromJsonAsync<QuotaBody>(new Uri("/api/v1/ai/quota", UriKind.Relative));

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.Equal(2, quota!.Used);
        Assert.Equal(2, quota.Limit);
    }

    [Fact]
    public async Task DailyQuota_HoldsForParallelRequests()
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("Ai:DailyLimitPerUser", "2"));
        var coach = await StaffHelpers.LoginAsync(limited.CreateClient(), email, password);

        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ =>
            coach.PostAsJsonAsync("/api/v1/ai/messages/draft", new { intent = "אימון מחר ב-18:00", tone = "Friendly" })));

        Assert.Equal(2, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(10, responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));
    }
}
