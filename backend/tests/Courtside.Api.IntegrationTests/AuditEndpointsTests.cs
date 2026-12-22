using System.Net;
using System.Net.Http.Json;

using Courtside.Core.Entities;
using Courtside.Data.Persistence;
using Courtside.Services.Privacy;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using static Courtside.Api.IntegrationTests.TestHelpers;

namespace Courtside.Api.IntegrationTests;

/// <summary>The audit trail: what gets recorded, who may read it, and that the database keeps it append-only.</summary>
[Collection(nameof(ApiTestGroup))]
public sealed class AuditEndpointsTests(CourtsideApiFactory factory)
{
    private sealed record TeamBody(Guid Id);

    private sealed record Entry(long Id, Guid? UserId, string? UserName, string Action, string EntityType, string? EntityId, string? IpAddress, string? Details);

    private sealed record Page(List<Entry> Items, int TotalCount);

    [Fact]
    public async Task Sign_ins_and_roster_reads_are_recorded_and_visible_to_the_hall_admin()
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "wrong-password-123" })).StatusCode);
        var coach = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        var team = (await (await coach.PostAsJsonAsync("/api/v1/teams",
            new { name = $"AU {Guid.NewGuid():N}"[..14], ageGroup = "U14", color = "#22C55E", isActive = true })).Content.ReadFromJsonAsync<TeamBody>())!;
        (await coach.GetAsync(new Uri($"/api/v1/teams/{team.Id}/players", UriKind.Relative))).EnsureSuccessStatusCode();

        var admin = await factory.LoginAsAsync("Admin");
        var roster = await admin.GetFromJsonAsync<Page>(new Uri($"/api/v1/audit?action=roster.viewed&pageSize=100", UriKind.Relative));
        var view = Assert.Single(roster!.Items, e => e.EntityId == team.Id.ToString());
        Assert.Equal("Second Coach", view.UserName);
        Assert.False(string.IsNullOrEmpty(view.IpAddress));

        var logins = await admin.GetFromJsonAsync<Page>(new Uri($"/api/v1/audit?action=auth.login&userId={view.UserId}", UriKind.Relative));
        Assert.Contains(logins!.Items, e => e.Action == "auth.login.failed");
        Assert.Contains(logins.Items, e => e.Action == "auth.login.succeeded");
        // Ids only: the trail never copies the e-mail address.
        Assert.DoesNotContain(logins.Items, e => (e.Details ?? string.Empty).Contains(email, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("demo-admin")]
    [InlineData("Coach")]
    public async Task Only_a_real_hall_admin_can_read_the_audit_log(string who)
    {
        var client = who == "demo-admin" ? await factory.LoginAsDemoAsync("Admin") : await factory.LoginAsDemoAsync(who);
        var response = await client.GetAsync(new Uri("/api/v1/audit", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task The_database_rejects_rewriting_or_deleting_recent_audit_rows_but_retention_removes_old_ones()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var recent = new AuditLog { Action = "test.recent", EntityType = "Test", OccurredAt = DateTimeOffset.UtcNow };
        var old = new AuditLog { Action = "test.old", EntityType = "Test", OccurredAt = DateTimeOffset.UtcNow.AddMonths(-13) };
        db.AuditLogs.AddRange(recent, old);
        await db.SaveChangesAsync();

        var update = await Assert.ThrowsAsync<PostgresException>(() =>
            db.AuditLogs.Where(a => a.Id == recent.Id).ExecuteUpdateAsync(s => s.SetProperty(a => a.Action, "tampered")));
        Assert.Contains("append-only", update.MessageText, StringComparison.Ordinal);
        await Assert.ThrowsAsync<PostgresException>(() => db.AuditLogs.Where(a => a.Id == recent.Id).ExecuteDeleteAsync());

        var result = await scope.ServiceProvider.GetRequiredService<IDataRetentionService>().PurgeExpiredAsync(CancellationToken.None);
        Assert.True(result.AuditLogs >= 1);
        Assert.False(await db.AuditLogs.AnyAsync(a => a.Id == old.Id));
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Id == recent.Id));
    }
}
