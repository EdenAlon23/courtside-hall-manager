using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Courtside.Core.Entities;
using Courtside.Data.Persistence;
using Courtside.Services.Privacy;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using static Courtside.Api.IntegrationTests.TestHelpers;

namespace Courtside.Api.IntegrationTests;

/// <summary>Privacy rights: notice at registration and roster entry, data export, account deletion, real player deletion, retention.</summary>
[Collection(nameof(ApiTestGroup))]
public sealed class PrivacyEndpointsTests(CourtsideApiFactory factory)
{
    private static readonly string[] SmsAndInApp = ["Sms", "InApp"];

    private sealed record TeamBody(Guid Id);

    private sealed record RosterBody(Guid PlayerId, string? ConsentGivenBy);

    private sealed record ExportProfile(string Email, DateTimeOffset? PrivacyAcceptedAt);

    private sealed record ExportBody(ExportProfile Profile, List<object> Bookings);

    [Fact]
    public async Task Register_without_accepting_the_privacy_notice_is_rejected()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "No Consent", email = $"nc-{Guid.NewGuid():N}@courtside.test", password = "Strong-Pass-2026" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Export_returns_the_users_own_data_and_is_not_cached()
    {
        var (client, email, _) = await RegisterAsync();
        var response = await client.GetAsync(new Uri("/api/v1/me/data", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.Ordinal);
        var body = await response.Content.ReadFromJsonAsync<ExportBody>();
        Assert.Equal(email, body!.Profile.Email);
        Assert.NotNull(body.Profile.PrivacyAcceptedAt);
    }

    [Fact]
    public async Task Delete_account_needs_the_password_then_anonymizes_and_signs_out()
    {
        var (client, email, password) = await RegisterAsync();

        var wrong = await client.PostAsJsonAsync("/api/v1/me/delete", new { password = "not-my-password" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);

        var ok = await client.PostAsJsonAsync("/api/v1/me/delete", new { password });
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);

        var login = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Email == email));
        var deleted = await db.Users.Where(u => u.DeletedAt != null && u.FullName == "Deleted user").OrderByDescending(u => u.DeletedAt).FirstAsync();
        Assert.Null(deleted.PhoneE164);
        Assert.False(deleted.IsActive);
        Assert.False(await db.RefreshTokens.AnyAsync(t => t.UserId == deleted.Id));
    }

    [Fact]
    public async Task Demo_accounts_cannot_be_deleted()
    {
        var client = await factory.LoginAsDemoAsync("Player");
        var (_, password) = Demo("Player");
        var response = await client.PostAsJsonAsync("/api/v1/me/delete", new { password });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_coach_with_active_teams_cannot_delete_the_account()
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        var coach = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        (await coach.PostAsJsonAsync("/api/v1/teams",
            new { name = $"PV {Guid.NewGuid():N}"[..14], ageGroup = "U16", color = "#22C55E", isActive = true })).EnsureSuccessStatusCode();

        var response = await coach.PostAsJsonAsync("/api/v1/me/delete", new { password });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Adding_a_player_needs_the_coachs_privacy_notice_confirmation_and_records_the_consent_source()
    {
        var coach = await factory.NewCoachAsync();
        var team = await CreateTeamAsync(coach);

        var missing = await coach.PostAsJsonAsync($"/api/v1/teams/{team.Id}/players",
            new { fullName = "No Notice", phone = "0501112233", role = "Player" });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        var added = await coach.PostAsJsonAsync($"/api/v1/teams/{team.Id}/players",
            new { fullName = "Kid", phone = "0501112244", consentMessaging = true, consentGivenBy = "Guardian", role = "Player", privacyNoticeGiven = true });
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var body = await added.Content.ReadFromJsonAsync<RosterBody>();
        Assert.Equal("Guardian", body!.ConsentGivenBy);
    }

    [Fact]
    public async Task Removing_a_player_from_their_last_team_deletes_the_player_and_delivery_history()
    {
        var coach = await factory.NewCoachAsync();
        var team = await CreateTeamAsync(coach);
        var added = await (await coach.PostAsJsonAsync($"/api/v1/teams/{team.Id}/players",
            new { fullName = "Gone Soon", phone = "0507770011", birthDate = "2012-05-01", guardianName = "Parent", guardianPhone = "0507770012", consentMessaging = true, role = "Player", privacyNoticeGiven = true }))
            .Content.ReadFromJsonAsync<RosterBody>();
        (await coach.PostAsJsonAsync("/api/v1/messages", new { teamId = team.Id, body = $"practice moved {Guid.NewGuid():N}", channels = SmsAndInApp })).EnsureSuccessStatusCode();

        var removed = await coach.DeleteAsync(new Uri($"/api/v1/teams/{team.Id}/players/{added!.PlayerId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        Assert.False(await db.Players.AnyAsync(p => p.Id == added.PlayerId));
        Assert.False(await db.MessageRecipients.AnyAsync(r => r.PlayerId == added.PlayerId));
    }

    [Fact]
    public async Task Retention_purge_deletes_old_tokens_messages_and_ai_rows_but_keeps_fresh_ones()
    {
        var (client, email, _) = await RegisterAsync();
        _ = client;
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var user = await db.Users.SingleAsync(u => u.Email == email);
        var old = DateTimeOffset.UtcNow.AddDays(-400);
        var oldToken = new RefreshToken { Id = Guid.CreateVersion7(), UserId = user.Id, TokenHash = Guid.NewGuid().ToString("N"), CreatedAt = old, ExpiresAt = old.AddDays(7), CreatedByIp = "203.0.113.9" };
        var oldAi = new AiUsageLog { Id = Guid.CreateVersion7(), UserId = user.Id, Provider = "test", CreatedAt = old };
        var oldMessage = new Message { Id = Guid.CreateVersion7(), SenderUserId = user.Id, Body = "old", CreatedAt = old };
        var newMessage = new Message { Id = Guid.CreateVersion7(), SenderUserId = user.Id, Body = "new", CreatedAt = DateTimeOffset.UtcNow };
        db.AddRange(oldToken, oldAi, oldMessage, newMessage);
        await db.SaveChangesAsync();

        var result = await scope.ServiceProvider.GetRequiredService<IDataRetentionService>().PurgeExpiredAsync(CancellationToken.None);

        Assert.True(result.RefreshTokens >= 1);
        Assert.True(result.Messages >= 1);
        Assert.True(result.AiUsageLogs >= 1);
        Assert.False(await db.RefreshTokens.AnyAsync(t => t.Id == oldToken.Id));
        Assert.False(await db.AiUsageLogs.AnyAsync(l => l.Id == oldAi.Id));
        Assert.False(await db.Messages.AnyAsync(m => m.Id == oldMessage.Id));
        Assert.True(await db.Messages.AnyAsync(m => m.Id == newMessage.Id));
        Assert.True(await db.RefreshTokens.AnyAsync(t => t.UserId == user.Id), "The live session token must survive.");
    }

    [Fact]
    public async Task Retention_purge_removes_stale_players_without_a_team_but_keeps_recent_ones()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var now = DateTimeOffset.UtcNow;
        static Player NewOrphan(DateTimeOffset at) => new() { Id = Guid.CreateVersion7(), FullName = "Orphan", PhoneE164 = "+972501112233", CreatedAt = at, UpdatedAt = at };
        var stale = NewOrphan(now.AddDays(-40));
        var recent = NewOrphan(now);
        db.AddRange(stale, recent);
        await db.SaveChangesAsync();

        var result = await scope.ServiceProvider.GetRequiredService<IDataRetentionService>().PurgeExpiredAsync(CancellationToken.None);

        Assert.True(result.OrphanPlayers >= 1);
        Assert.False(await db.Players.AnyAsync(p => p.Id == stale.Id));
        Assert.True(await db.Players.AnyAsync(p => p.Id == recent.Id));
    }

    private static async Task<TeamBody> CreateTeamAsync(HttpClient coach) =>
        (await (await coach.PostAsJsonAsync("/api/v1/teams",
            new { name = $"PV {Guid.NewGuid():N}"[..14], ageGroup = "U14", color = "#22C55E", isActive = true }))
            .Content.ReadFromJsonAsync<TeamBody>())!;

    private async Task<(HttpClient Client, string Email, string Password)> RegisterAsync()
    {
        var client = factory.CreateClient();
        var email = $"privacy-{Guid.NewGuid():N}@courtside.test";
        const string password = "Privacy-Pass-2026";
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new { fullName = "Privacy User", email, password, acceptedPrivacyPolicy = true });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<AuthBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return (client, email, password);
    }
}
