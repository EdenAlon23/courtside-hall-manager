using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using Courtside.Services.Messaging;

using Microsoft.Extensions.DependencyInjection;

namespace Courtside.Api.IntegrationTests;

[Collection(nameof(ApiTestGroup))]
public sealed class TeamsAndMessagingEndpointsTests(CourtsideApiFactory factory)
{
    private sealed record TeamBody(Guid Id, string Name, Guid CoachUserId, int PlayerCount, bool CanManage);

    private sealed record RosterBody(Guid PlayerId, string FullName, string PhoneE164, short? JerseyNumber, bool ConsentMessaging, bool HasAppAccount, List<string> OtherTeams);

    private sealed record MessageBody(Guid Id, int RecipientCount, DeliveryBody Delivery);

    private sealed record DeliveryBody(int Queued, int Sent, int Delivered, int Failed, int Skipped);

    private sealed record RecipientBody(Guid PlayerId, string Channel, string? Destination, string Status, string? Error);

    private sealed record InboxBody(Guid Id, string Body, bool IsRead);

    private sealed record EventBody(Guid Id, Guid TeamId, Guid? BookingId, string Title, bool IsCancelled, int GoingCount, int RosterCount, string? MyRsvp);

    private sealed record RsvpRow(Guid PlayerId, string FullName, string? Status);

    private sealed record BookingBody(Guid Id);

    private static readonly string[] InAppAndSms = ["InApp", "Sms"];
    private static readonly string[] SmsOnly = ["Sms"];
    private static readonly string[] InAppOnly = ["InApp"];

    private static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid():N}"[..(prefix.Length + 9)];

    private static async Task<TeamBody> CreateTeamAsync(HttpClient client, string? name = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/teams", new { name = name ?? UniqueName("קבוצה"), ageGroup = "U14", color = "#22C55E", isActive = true });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TeamBody>())!;
    }

    private static async Task<RosterBody> AddPlayerAsync(HttpClient client, Guid teamId, string name, string phone, short? jersey, bool consent)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/teams/{teamId}/players",
            new { fullName = name, phone, jerseyNumber = jersey, consentMessaging = consent, role = "Player", privacyNoticeGiven = true });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RosterBody>())!;
    }

    private async Task<int> RunOutboxAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IOutboxProcessor>().ProcessBatchAsync(CancellationToken.None);
    }

    [Fact]
    public async Task MessageToATeamWithoutPlayers_Returns400()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);

        var response = await coach.PostAsJsonAsync("/api/v1/messages", new { teamId = team.Id, body = "שלום", channels = InAppOnly });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("playerIds", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Coach_CreatesTeam_AndDuplicateNameIs409_PlayerCannotCreate()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var player = await factory.LoginAsAsync("Player");
        var name = UniqueName("כוכבי");

        var team = await CreateTeamAsync(coach, name);
        var duplicate = await coach.PostAsJsonAsync("/api/v1/teams", new { name, color = "#22C55E", isActive = true });
        var byPlayer = await player.PostAsJsonAsync("/api/v1/teams", new { name = UniqueName("x"), color = "#22C55E", isActive = true });

        Assert.True(team.CanManage);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byPlayer.StatusCode);
    }

    [Fact]
    public async Task Roster_NormalizesPhone_RejectsDuplicateJerseyAndBadPhone()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);

        var added = await AddPlayerAsync(coach, team.Id, "שחקן בדיקה", "050-123-4567", 9, consent: true);
        var sameJersey = await coach.PostAsJsonAsync($"/api/v1/teams/{team.Id}/players", new { fullName = "אחר", phone = "0521234567", jerseyNumber = 9, role = "Player", privacyNoticeGiven = true });
        var badPhone = await coach.PostAsJsonAsync($"/api/v1/teams/{team.Id}/players", new { fullName = "אחר", phone = "12345", role = "Player", privacyNoticeGiven = true });

        Assert.Equal("+972501234567", added.PhoneE164);
        Assert.Equal(HttpStatusCode.Conflict, sameJersey.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badPhone.StatusCode);
    }

    [Fact]
    public async Task AnotherCoach_CannotSeeOrChangeTheRoster_PlayerCannotReadPhones()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var otherCoach = await factory.NewCoachAsync();
        var player = await factory.LoginAsAsync("Player");
        var team = await CreateTeamAsync(coach);
        var member = await AddPlayerAsync(coach, team.Id, "שחקן פרטי", "0541112233", null, consent: false);

        var read = await otherCoach.GetAsync(new Uri($"/api/v1/teams/{team.Id}/players", UriKind.Relative));
        var add = await otherCoach.PostAsJsonAsync($"/api/v1/teams/{team.Id}/players", new { fullName = "x", phone = "0541112234", role = "Player", privacyNoticeGiven = true });
        var remove = await otherCoach.DeleteAsync(new Uri($"/api/v1/teams/{team.Id}/players/{member.PlayerId}", UriKind.Relative));
        var byPlayer = await player.GetAsync(new Uri($"/api/v1/teams/{team.Id}/players", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, add.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, remove.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byPlayer.StatusCode);
    }

    [Fact]
    public async Task SamePlayer_CanBeOnTwoTeams()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var first = await CreateTeamAsync(coach);
        var second = await CreateTeamAsync(coach);
        var player = await AddPlayerAsync(coach, first.Id, "שחקן כפול", "0531231234", 3, consent: true);

        var link = await coach.PostAsJsonAsync($"/api/v1/teams/{second.Id}/players", new { playerId = player.PlayerId, jerseyNumber = 3, role = "Player" });
        var again = await coach.PostAsJsonAsync($"/api/v1/teams/{second.Id}/players", new { playerId = player.PlayerId, role = "Player" });

        Assert.Equal(HttpStatusCode.Created, link.StatusCode);
        Assert.Contains(first.Name, (await link.Content.ReadFromJsonAsync<RosterBody>())!.OtherTeams);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task TeamMessage_SkipsWithoutConsent_DeliversThroughOutbox_AndReachesPlayerInbox()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var player = await factory.LoginAsAsync("Player");
        var team = (await coach.GetFromJsonAsync<List<TeamBody>>(new Uri("/api/v1/teams/details", UriKind.Relative)))!
            .Single(t => t.Name == "הפועל נוער (דמו)");
        var body = $"אימון מחר ב-18:00 {Guid.NewGuid():N}";

        var send = await coach.PostAsJsonAsync("/api/v1/messages", new { teamId = team.Id, body, channels = InAppAndSms });
        Assert.Equal(HttpStatusCode.Accepted, send.StatusCode);
        var message = (await send.Content.ReadFromJsonAsync<MessageBody>())!;

        Assert.Equal(team.PlayerCount, message.RecipientCount);
        Assert.True(message.Delivery.Skipped > 0); // no consent for SMS / no app account for in-app
        Assert.True(message.Delivery.Queued > 0);

        Assert.True(await RunOutboxAsync() > 0);

        var recipients = await coach.GetFromJsonAsync<List<RecipientBody>>(new Uri($"/api/v1/messages/{message.Id}/recipients", UriKind.Relative));
        Assert.DoesNotContain(recipients!, r => r.Status is "Queued" or "Sending");
        Assert.All(recipients!.Where(r => r.Channel == "Sms" && r.Status == "Skipped"), r => Assert.Contains("BR-06", r.Error, StringComparison.Ordinal));
        Assert.All(recipients!.Where(r => r.Channel == "Sms" && r.Destination is not null), r => Assert.Contains("***", r.Destination, StringComparison.Ordinal));

        var inbox = await player.GetFromJsonAsync<List<InboxBody>>(new Uri("/api/v1/me/inbox", UriKind.Relative));
        var item = inbox!.Single(i => i.Body == body);
        Assert.False(item.IsRead);
        Assert.Equal(HttpStatusCode.NoContent, (await player.PostAsync(new Uri($"/api/v1/me/inbox/{item.Id}/read", UriKind.Relative), null)).StatusCode);
    }

    [Fact]
    public async Task Message_ToAnotherCoachsTeam_Is404_AndPlayersCannotSend()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var otherCoach = await factory.NewCoachAsync();
        var player = await factory.LoginAsAsync("Player");
        var team = await CreateTeamAsync(coach);

        var byOther = await otherCoach.PostAsJsonAsync("/api/v1/messages", new { teamId = team.Id, body = "spam", channels = SmsOnly });
        var byPlayer = await player.PostAsJsonAsync("/api/v1/messages", new { teamId = team.Id, body = "spam", channels = InAppOnly });

        Assert.Equal(HttpStatusCode.NotFound, byOther.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byPlayer.StatusCode);
    }

    [Fact]
    public async Task Events_PlayerRsvps_CoachSeesAnswers_OutsidersCannot()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var player = await factory.LoginAsAsync("Player");
        var otherCoach = await factory.NewCoachAsync();
        var team = (await coach.GetFromJsonAsync<List<TeamBody>>(new Uri("/api/v1/teams/details", UriKind.Relative)))!
            .Single(t => t.Name == "הפועל נוער (דמו)");
        var start = DateTime.UtcNow.AddDays(60).Date.AddHours(19).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

        var created = await coach.PostAsJsonAsync($"/api/v1/teams/{team.Id}/events", new { type = "Game", title = "משחק ליגה", startLocal = start, durationMinutes = 90, location = "אולם" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var ev = (await created.Content.ReadFromJsonAsync<EventBody>())!;

        var rsvp = await player.PutAsJsonAsync($"/api/v1/events/{ev.Id}/rsvp", new { status = "Going" });
        var answers = await coach.GetFromJsonAsync<List<RsvpRow>>(new Uri($"/api/v1/events/{ev.Id}/rsvps", UriKind.Relative));
        var mine = await player.GetFromJsonAsync<List<EventBody>>(new Uri("/api/v1/events/mine?to=" + Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(90).ToString("O")), UriKind.Relative));
        var outsider = await otherCoach.GetAsync(new Uri($"/api/v1/events/{ev.Id}/rsvps", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, rsvp.StatusCode);
        Assert.Equal(1, (await rsvp.Content.ReadFromJsonAsync<EventBody>())!.GoingCount);
        Assert.Equal(team.PlayerCount, answers!.Count);
        Assert.Single(answers, a => a.Status == "Going");
        Assert.Equal("Going", mine!.Single(e => e.Id == ev.Id).MyRsvp);
        Assert.Equal(HttpStatusCode.NotFound, outsider.StatusCode);
    }

    [Fact]
    public async Task BookingWithTeamEvent_CreatesPractice_AndCancellingTheBookingCancelsIt()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var coach = await factory.LoginAsAsync("Coach");
        var court = await admin.PostAsJsonAsync("/api/v1/courts", new { name = $"E-{Guid.NewGuid():N}"[..14], hourlyRate = 100m, isActive = true, sortOrder = 600 });
        var courtId = (await court.Content.ReadFromJsonAsync<BookingBody>())!.Id;
        var team = (await coach.GetFromJsonAsync<List<TeamBody>>(new Uri("/api/v1/teams/details", UriKind.Relative)))!.First();
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(61));
        var startLocal = day.ToDateTime(new TimeOnly(10, 0)).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

        var booking = await coach.PostAsJsonAsync("/api/v1/bookings", new { courtId, teamId = team.Id, startLocal, durationMinutes = 60, createTeamEvent = true });
        booking.EnsureSuccessStatusCode();
        var bookingId = (await booking.Content.ReadFromJsonAsync<BookingBody>())!.Id;
        var range = $"?from={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(59).ToString("O"))}&to={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(63).ToString("O"))}";

        var before = await coach.GetFromJsonAsync<List<EventBody>>(new Uri($"/api/v1/teams/{team.Id}/events{range}", UriKind.Relative));
        (await coach.PostAsJsonAsync($"/api/v1/bookings/{bookingId}/cancel", new { reason = "test" })).EnsureSuccessStatusCode();
        var after = await coach.GetFromJsonAsync<List<EventBody>>(new Uri($"/api/v1/teams/{team.Id}/events{range}", UriKind.Relative));

        Assert.False(before!.Single(e => e.BookingId == bookingId).IsCancelled);
        Assert.True(after!.Single(e => e.BookingId == bookingId).IsCancelled);
    }

    [Fact]
    public async Task SeededPlayer_SeesOwnTeamAndWelcomeMessage()
    {
        var player = await factory.LoginAsAsync("Player");

        var teams = await player.GetFromJsonAsync<List<TeamBody>>(new Uri("/api/v1/teams/details", UriKind.Relative));
        var inbox = await player.GetFromJsonAsync<List<InboxBody>>(new Uri("/api/v1/me/inbox", UriKind.Relative));

        Assert.Contains(teams!, t => t.Name == "הפועל נוער (דמו)" && !t.CanManage);
        Assert.Contains(inbox!, i => i.Body.Contains("ברוכים", StringComparison.Ordinal) || i.Body.Contains("היי לכולם", StringComparison.Ordinal));
    }
}
