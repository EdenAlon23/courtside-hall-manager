using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using static Courtside.Api.IntegrationTests.TestHelpers;

namespace Courtside.Api.IntegrationTests;

/// <summary>
/// User administration (A2/A4): role/status changes, and connecting an account to a player's card.
/// </summary>
[Collection(nameof(ApiTestGroup))]
public sealed class UserAdministrationEndpointsTests(CourtsideApiFactory factory)
{
    private sealed record TeamBody(Guid Id);

    private sealed record RosterBody(Guid PlayerId);

    private sealed record ConnectedPlayerBody(Guid PlayerId, string FullName, List<string> TeamNames);

    private sealed record AdminUserBody(Guid Id, string FullName, string Email, string? Phone, string Role, bool IsActive, bool IsSharedDemo, ConnectedPlayerBody? Player);

    private sealed record PagedAdminUsers(List<AdminUserBody> Items, int Page, int PageSize, int TotalCount);

    private sealed record CandidateBody(Guid PlayerId, string FullName, string PhoneMasked, List<string> TeamNames, bool PhoneMatches);

    private sealed record AuditEntry(Guid? UserId, string Action, string? EntityId, string? Details);

    private sealed record AuditPage(List<AuditEntry> Items);

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    /// <summary>Registers a brand-new Player account through the public API, optionally with a phone.</summary>
    private async Task<(HttpClient Client, Guid UserId, string Email)> RegisterPlayerAsync(string? phone = null)
    {
        var client = factory.CreateClient();
        var email = $"{Unique("useradmin")}@courtside.test";
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "New Player", email, password = "Original-Pass-2026", phone, acceptedPrivacyPolicy = true });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<AuthBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return (client, body.User.Id, email);
    }

    /// <summary>A fresh team (owned by a fresh coach), so roster rows never collide with seeded demo data.</summary>
    private async Task<Guid> NewTeamAsync()
    {
        var coach = await factory.NewCoachCredentialsAsync();
        var coachClient = await StaffHelpers.LoginAsync(factory.CreateClient(), coach.Email, coach.Password);
        var response = await coachClient.PostAsJsonAsync("/api/v1/teams",
            new { name = Unique("קבוצה"), ageGroup = (string?)null, color = "#112233", isActive = true });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TeamBody>())!.Id;
    }

    /// <summary>A player's card, on the given team, not connected to any account.</summary>
    private static async Task<Guid> NewCardAsync(HttpClient admin, Guid teamId, string phone, string? name = null)
    {
        var response = await admin.PostAsJsonAsync($"/api/v1/teams/{teamId}/players",
            new { fullName = name ?? Unique("Player Card"), phone, privacyNoticeGiven = true, role = "Player" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RosterBody>())!.PlayerId;
    }

    private static async Task<Guid> DemoUserIdAsync(HttpClient admin, string role)
    {
        var (email, _) = Demo(role);
        var users = await admin.GetFromJsonAsync<PagedAdminUsers>(new Uri($"/api/v1/users?search={email}", UriKind.Relative));
        return users!.Items.Single().Id;
    }

    private static async Task<HttpClient> ClientForAsync(CourtsideApiFactory factory, string? role) =>
        role switch
        {
            null => factory.CreateClient(),
            "demo-admin" => await factory.LoginAsDemoAsync("Admin"),
            _ => await factory.LoginAsAsync(role),
        };

    // ---- Authorization: anonymous / player / coach / shared demo admin, for every endpoint ----

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Player", HttpStatusCode.Forbidden)]
    [InlineData("Coach", HttpStatusCode.Forbidden)]
    [InlineData("demo-admin", HttpStatusCode.Forbidden)]
    public async Task List_Authorization(string? role, HttpStatusCode expected)
    {
        var client = await ClientForAsync(factory, role);
        Assert.Equal(expected, (await client.GetAsync(new Uri("/api/v1/users", UriKind.Relative))).StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Player", HttpStatusCode.Forbidden)]
    [InlineData("Coach", HttpStatusCode.Forbidden)]
    [InlineData("demo-admin", HttpStatusCode.Forbidden)]
    public async Task ChangeRole_Authorization(string? role, HttpStatusCode expected)
    {
        var client = await ClientForAsync(factory, role);
        Assert.Equal(expected, (await client.PatchAsJsonAsync($"/api/v1/users/{Guid.NewGuid()}/role", new { role = "Coach" })).StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Player", HttpStatusCode.Forbidden)]
    [InlineData("Coach", HttpStatusCode.Forbidden)]
    [InlineData("demo-admin", HttpStatusCode.Forbidden)]
    public async Task ChangeStatus_Authorization(string? role, HttpStatusCode expected)
    {
        var client = await ClientForAsync(factory, role);
        Assert.Equal(expected, (await client.PatchAsJsonAsync($"/api/v1/users/{Guid.NewGuid()}/status", new { isActive = false })).StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Player", HttpStatusCode.Forbidden)]
    [InlineData("Coach", HttpStatusCode.Forbidden)]
    [InlineData("demo-admin", HttpStatusCode.Forbidden)]
    public async Task Candidates_Authorization(string? role, HttpStatusCode expected)
    {
        var client = await ClientForAsync(factory, role);
        Assert.Equal(expected, (await client.GetAsync(new Uri($"/api/v1/users/{Guid.NewGuid()}/player-candidates", UriKind.Relative))).StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Player", HttpStatusCode.Forbidden)]
    [InlineData("Coach", HttpStatusCode.Forbidden)]
    [InlineData("demo-admin", HttpStatusCode.Forbidden)]
    public async Task Connect_Authorization(string? role, HttpStatusCode expected)
    {
        var client = await ClientForAsync(factory, role);
        Assert.Equal(expected, (await client.PutAsJsonAsync($"/api/v1/users/{Guid.NewGuid()}/player", new { playerId = Guid.NewGuid() })).StatusCode);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("Player", HttpStatusCode.Forbidden)]
    [InlineData("Coach", HttpStatusCode.Forbidden)]
    [InlineData("demo-admin", HttpStatusCode.Forbidden)]
    public async Task Disconnect_Authorization(string? role, HttpStatusCode expected)
    {
        var client = await ClientForAsync(factory, role);
        Assert.Equal(expected, (await client.DeleteAsync(new Uri($"/api/v1/users/{Guid.NewGuid()}/player", UriKind.Relative))).StatusCode);
    }

    // ---- Rules table: one test per row ----

    [Fact]
    public async Task Connect_UnknownUserId_Returns404()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var playerId = await NewCardAsync(admin, teamId, "+972501110001");

        var response = await admin.PutAsJsonAsync($"/api/v1/users/{Guid.NewGuid()}/player", new { playerId });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Connect_UnknownPlayerId_Returns404()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var (_, userId, _) = await RegisterPlayerAsync();

        var response = await admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Connect_CardOnNoTeam_Returns404()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var (_, userId, _) = await RegisterPlayerAsync();
        var orphanPlayerId = await InsertTeamlessPlayerAsync();

        var response = await admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId = orphanPlayerId });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Connect_AccountRoleIsNotPlayer_Returns409()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var playerId = await NewCardAsync(admin, teamId, "+972501110002");
        var (coachEmail, _) = await factory.NewCoachCredentialsAsync();
        var coachId = (await admin.GetFromJsonAsync<PagedAdminUsers>(new Uri($"/api/v1/users?search={coachEmail}", UriKind.Relative)))!.Items.Single().Id;

        var response = await admin.PutAsJsonAsync($"/api/v1/users/{coachId}/player", new { playerId });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("Coach")]
    [InlineData("Player")]
    public async Task Connect_TargetIsSharedDemoAccount_Returns403(string demoRole)
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var playerId = await NewCardAsync(admin, teamId, "+972501110003");
        var demoUserId = await DemoUserIdAsync(admin, demoRole);

        var response = await admin.PutAsJsonAsync($"/api/v1/users/{demoUserId}/player", new { playerId });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Disconnect_TargetIsSharedDemoAccount_Returns403()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var demoUserId = await DemoUserIdAsync(admin, "Player");

        var response = await admin.DeleteAsync(new Uri($"/api/v1/users/{demoUserId}/player", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Connect_CardAlreadyConnectedToAnotherAccount_Returns409()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var playerId = await NewCardAsync(admin, teamId, "+972501110004");
        var (_, firstUserId, _) = await RegisterPlayerAsync();
        var (_, secondUserId, _) = await RegisterPlayerAsync();
        (await admin.PutAsJsonAsync($"/api/v1/users/{firstUserId}/player", new { playerId })).EnsureSuccessStatusCode();

        var response = await admin.PutAsJsonAsync($"/api/v1/users/{secondUserId}/player", new { playerId });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Connect_AccountAlreadyConnectedToAnotherCard_Returns409()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var firstCard = await NewCardAsync(admin, teamId, "+972501110005");
        var secondCard = await NewCardAsync(admin, teamId, "+972501110006");
        var (_, userId, _) = await RegisterPlayerAsync();
        (await admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId = firstCard })).EnsureSuccessStatusCode();

        var response = await admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId = secondCard });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Connect_SameConnectionAgain_Returns200()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var playerId = await NewCardAsync(admin, teamId, "+972501110007");
        var (_, userId, _) = await RegisterPlayerAsync();
        (await admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId })).EnsureSuccessStatusCode();

        var response = await admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(playerId, (await response.Content.ReadFromJsonAsync<AdminUserBody>())!.Player!.PlayerId);
    }

    [Fact]
    public async Task Connect_TwoConcurrentRequestsForTheSameCard_OnlyOneSucceeds()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var playerId = await NewCardAsync(admin, teamId, "+972501110008");
        var (_, firstUserId, _) = await RegisterPlayerAsync();
        var (_, secondUserId, _) = await RegisterPlayerAsync();

        var first = admin.PutAsJsonAsync($"/api/v1/users/{firstUserId}/player", new { playerId });
        var second = admin.PutAsJsonAsync($"/api/v1/users/{secondUserId}/player", new { playerId });
        var results = await Task.WhenAll(first, second);

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Connect_RacingARoleChange_RepeatedlyRun_NeverLeavesANonPlayerAccountConnectedToACard()
    {
        // Regression for the race: a connect reading the account's role just before a concurrent role change takes
        // effect could still go on to connect the card, leaving a non-Player account connected. Locking the user
        // row in both operations (and re-checking the role only after the lock) must rule this out, every time.
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();

        for (var i = 0; i < 20; i++)
        {
            var (_, userId, _) = await RegisterPlayerAsync();
            var playerId = await NewCardAsync(admin, teamId, $"+97250211{i:D4}");

            var roleChange = admin.PatchAsJsonAsync($"/api/v1/users/{userId}/role", new { role = "Coach" });
            var connect = admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId });
            var results = await Task.WhenAll(roleChange, connect);

            // Never a 500 either way, whichever order they land in.
            Assert.All(results, r => Assert.True(r.IsSuccessStatusCode || r.StatusCode == HttpStatusCode.Conflict));
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var nonPlayerStillConnected = await db.Players.AsNoTracking()
            .Where(p => p.UserId != null)
            .Join(db.Users.AsNoTracking(), p => p.UserId, u => u.Id, (p, u) => u.Role)
            .AnyAsync(role => role != UserRole.Player);

        Assert.False(nonPlayerStillConnected);
    }

    // ---- Disconnect, including the role-change rule ----

    [Fact]
    public async Task Disconnect_WhenNothingConnected_Returns204()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var (_, userId, _) = await RegisterPlayerAsync();

        var response = await admin.DeleteAsync(new Uri($"/api/v1/users/{userId}/player", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Disconnect_RemovesTheConnection()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var playerId = await NewCardAsync(admin, teamId, "+972501110009");
        var (_, userId, _) = await RegisterPlayerAsync();
        (await admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId })).EnsureSuccessStatusCode();

        var disconnect = await admin.DeleteAsync(new Uri($"/api/v1/users/{userId}/player", UriKind.Relative));
        var reconnect = await admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId });

        Assert.Equal(HttpStatusCode.NoContent, disconnect.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reconnect.StatusCode); // free again, not a 409
    }

    [Fact]
    public async Task ChangingRoleAwayFromPlayer_DisconnectsTheCard_AndSignsOutTheSession()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var playerId = await NewCardAsync(admin, teamId, "+972501110010");
        var (playerClient, userId, _) = await RegisterPlayerAsync();
        (await admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId })).EnsureSuccessStatusCode();
        // The old access token is only rejected once its claims are checked against the live DB (same as any other
        // role/active-flag change): confirm it works before the change, then must fail after.
        (await playerClient.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative))).EnsureSuccessStatusCode();

        var changed = await admin.PatchAsJsonAsync($"/api/v1/users/{userId}/role", new { role = "Coach" });

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var body = await changed.Content.ReadFromJsonAsync<AdminUserBody>();
        Assert.Null(body!.Player);
        // The session is revoked: the access token this user was using is now rejected.
        var staleTokenCheck = await playerClient.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, staleTokenCheck.StatusCode);
        // And the card is free again for someone else.
        var (_, otherUserId, _) = await RegisterPlayerAsync();
        var reconnectElsewhere = await admin.PutAsJsonAsync($"/api/v1/users/{otherUserId}/player", new { playerId });
        Assert.Equal(HttpStatusCode.OK, reconnectElsewhere.StatusCode);
    }

    [Fact]
    public async Task ChangingRoleBetweenNonPlayerRoles_DoesNotTouchAnyCard()
    {
        // Rule is specifically "from Player"; Coach -> Admin (etc.) must not disconnect anything by accident.
        var admin = await factory.LoginAsAsync("Admin");
        var (coachEmail, coachPassword) = await factory.NewCoachCredentialsAsync();
        var coachId = (await admin.GetFromJsonAsync<PagedAdminUsers>(new Uri($"/api/v1/users?search={coachEmail}", UriKind.Relative)))!.Items.Single().Id;
        var coachClient = await StaffHelpers.LoginAsync(factory.CreateClient(), coachEmail, coachPassword);

        var response = await admin.PatchAsJsonAsync($"/api/v1/users/{coachId}/role", new { role = "Admin" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Still signed out (role claim changed), same as any role change, but unrelated to card connections.
        Assert.Equal(HttpStatusCode.Unauthorized, (await coachClient.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative))).StatusCode);
    }

    // ---- No-op rules: the same role or status again has no side effect ----

    [Fact]
    public async Task ChangeRole_ToTheRoleItAlreadyHas_IsANoOp_NoSignOutNoAudit()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var (playerClient, userId, _) = await RegisterPlayerAsync();
        (await playerClient.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative))).EnsureSuccessStatusCode();

        var response = await admin.PatchAsJsonAsync($"/api/v1/users/{userId}/role", new { role = "Player" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // No sign-out: the session from before this (no-op) call keeps working.
        Assert.Equal(HttpStatusCode.OK, (await playerClient.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative))).StatusCode);

        var audit = await admin.GetFromJsonAsync<AuditPage>(new Uri("/api/v1/audit?action=user.role.changed&pageSize=100", UriKind.Relative));
        Assert.DoesNotContain(audit!.Items, e => e.EntityId == userId.ToString());
    }

    [Fact]
    public async Task ChangeStatus_ToTheStatusItAlreadyHas_IsANoOp_NoAudit()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var (playerClient, userId, _) = await RegisterPlayerAsync();
        (await playerClient.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative))).EnsureSuccessStatusCode();

        var response = await admin.PatchAsJsonAsync($"/api/v1/users/{userId}/status", new { isActive = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // No sign-out: nothing actually changed.
        Assert.Equal(HttpStatusCode.OK, (await playerClient.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative))).StatusCode);

        var audit = await admin.GetFromJsonAsync<AuditPage>(new Uri("/api/v1/audit?action=user.status.changed&pageSize=100", UriKind.Relative));
        Assert.DoesNotContain(audit!.Items, e => e.EntityId == userId.ToString());
    }

    // ---- Status changes: deactivating signs out and blocks sign-in, reactivating allows it again ----

    [Fact]
    public async Task ChangeStatus_Deactivating_SignsOutAndBlocksSignIn_Reactivating_AllowsSignInAgain()
    {
        const string password = "Original-Pass-2026";
        var admin = await factory.LoginAsAsync("Admin");
        var (playerClient, userId, email) = await RegisterPlayerAsync();
        (await playerClient.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative))).EnsureSuccessStatusCode();

        var deactivate = await admin.PatchAsJsonAsync($"/api/v1/users/{userId}/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        Assert.False((await deactivate.Content.ReadFromJsonAsync<AdminUserBody>())!.IsActive);

        // The existing session is signed out.
        Assert.Equal(HttpStatusCode.Unauthorized, (await playerClient.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative))).StatusCode);
        // And signing in again is blocked while inactive.
        var blockedLogin = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.Unauthorized, blockedLogin.StatusCode);

        var reactivate = await admin.PatchAsJsonAsync($"/api/v1/users/{userId}/status", new { isActive = true });
        Assert.Equal(HttpStatusCode.OK, reactivate.StatusCode);
        Assert.True((await reactivate.Content.ReadFromJsonAsync<AdminUserBody>())!.IsActive);

        var allowedLogin = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, allowedLogin.StatusCode);
    }

    // ---- An admin cannot act on their own account ----

    [Fact]
    public async Task ChangeRole_OnOwnAccount_Returns409()
    {
        var (admin, adminId) = await NewAdminAsync();

        var response = await admin.PatchAsJsonAsync($"/api/v1/users/{adminId}/role", new { role = "Coach" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_DeactivatingOwnAccount_Returns409()
    {
        var (admin, adminId) = await NewAdminAsync();

        var response = await admin.PatchAsJsonAsync($"/api/v1/users/{adminId}/status", new { isActive = false });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    /// <summary>A fresh (non-demo) admin, so these tests do not depend on the shared seeded hall admin's id.</summary>
    private async Task<(HttpClient Client, Guid Id)> NewAdminAsync()
    {
        var bootstrapAdmin = await factory.LoginAsAsync("Admin");
        var (coachEmail, coachPassword) = await factory.NewCoachCredentialsAsync();
        var newAdminId = (await bootstrapAdmin.GetFromJsonAsync<PagedAdminUsers>(new Uri($"/api/v1/users?search={coachEmail}", UriKind.Relative)))!.Items.Single().Id;
        (await bootstrapAdmin.PatchAsJsonAsync($"/api/v1/users/{newAdminId}/role", new { role = "Admin" })).EnsureSuccessStatusCode();
        var client = await StaffHelpers.LoginAsync(factory.CreateClient(), coachEmail, coachPassword);
        return (client, newAdminId);
    }

    // ---- Candidates: filtering, phone masking and ordering ----

    [Fact]
    public async Task Candidates_AccountRoleIsNotPlayer_Returns409()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var (coachEmail, _) = await factory.NewCoachCredentialsAsync();
        var coachId = (await admin.GetFromJsonAsync<PagedAdminUsers>(new Uri($"/api/v1/users?search={coachEmail}", UriKind.Relative)))!.Items.Single().Id;

        var response = await admin.GetAsync(new Uri($"/api/v1/users/{coachId}/player-candidates", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Candidates_WithoutSearch_OnlyReturnsCardsWithAMatchingPhone()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var phone = "+972501110011";
        var matching = await NewCardAsync(admin, teamId, phone, Unique("Matching"));
        await NewCardAsync(admin, teamId, "+972501110012", Unique("NonMatching"));
        var (_, userId, _) = await RegisterPlayerAsync(phone);

        var candidates = await admin.GetFromJsonAsync<List<CandidateBody>>(
            new Uri($"/api/v1/users/{userId}/player-candidates", UriKind.Relative));

        Assert.Single(candidates!, c => c.PlayerId == matching);
        Assert.All(candidates!, c => Assert.True(c.PhoneMatches));
        Assert.All(candidates!, c => Assert.DoesNotContain(phone, c.PhoneMasked, StringComparison.Ordinal));
        Assert.StartsWith(phone[..6], candidates![0].PhoneMasked, StringComparison.Ordinal);
        Assert.EndsWith(phone[^4..], candidates[0].PhoneMasked, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Candidates_WithSearch_MatchesByName_MatchingPhoneFirst()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var namePrefix = Unique("Zelda");
        var phone = "+972501110013";
        var matchingPhone = await NewCardAsync(admin, teamId, phone, $"{namePrefix} A");
        var otherPhone = await NewCardAsync(admin, teamId, "+972501110014", $"{namePrefix} B");
        var (_, userId, _) = await RegisterPlayerAsync(phone);

        var candidates = await admin.GetFromJsonAsync<List<CandidateBody>>(
            new Uri($"/api/v1/users/{userId}/player-candidates?search={namePrefix}", UriKind.Relative));

        Assert.Equal(2, candidates!.Count);
        Assert.Equal(matchingPhone, candidates[0].PlayerId);
        Assert.True(candidates[0].PhoneMatches);
        Assert.Equal(otherPhone, candidates[1].PlayerId);
        Assert.False(candidates[1].PhoneMatches);
    }

    [Fact]
    public async Task Candidates_ExcludesCardsAlreadyConnected()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var name = Unique("TakenCard");
        var playerId = await NewCardAsync(admin, teamId, "+972501110015", name);
        var (_, connectedUserId, _) = await RegisterPlayerAsync();
        (await admin.PutAsJsonAsync($"/api/v1/users/{connectedUserId}/player", new { playerId })).EnsureSuccessStatusCode();
        var (_, searchingUserId, _) = await RegisterPlayerAsync();

        var candidates = await admin.GetFromJsonAsync<List<CandidateBody>>(
            new Uri($"/api/v1/users/{searchingUserId}/player-candidates?search={name}", UriKind.Relative));

        Assert.Empty(candidates!);
    }

    [Fact]
    public async Task Candidates_ReturnsAtMost20()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var namePrefix = Unique("ManyCards");
        for (var i = 0; i < 25; i++)
        {
            await NewCardAsync(admin, teamId, $"+97250311{i:D4}", $"{namePrefix} {i:D2}");
        }
        var (_, userId, _) = await RegisterPlayerAsync();

        var candidates = await admin.GetFromJsonAsync<List<CandidateBody>>(
            new Uri($"/api/v1/users/{userId}/player-candidates?search={namePrefix}", UriKind.Relative));

        Assert.Equal(20, candidates!.Count);
    }

    // ---- The list shows the connected player and teams ----

    [Fact]
    public async Task List_ShowsTheConnectedPlayerAndItsTeams()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var cardName = Unique("Listed Player");
        var playerId = await NewCardAsync(admin, teamId, "+972501110016", cardName);
        var (_, userId, email) = await RegisterPlayerAsync();
        (await admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId })).EnsureSuccessStatusCode();

        var users = await admin.GetFromJsonAsync<PagedAdminUsers>(new Uri($"/api/v1/users?search={email}", UriKind.Relative));

        var row = Assert.Single(users!.Items);
        Assert.Equal(playerId, row.Player!.PlayerId);
        Assert.Equal(cardName, row.Player.FullName);
        Assert.Single(row.Player.TeamNames);
        Assert.False(row.IsSharedDemo);
    }

    // ---- Audit: ids only, never names or phones ----

    [Fact]
    public async Task AuditLog_ForConnectAndDisconnect_NeverContainsNamesOrPhones()
    {
        var admin = await factory.LoginAsAsync("Admin");
        var teamId = await NewTeamAsync();
        var cardName = Unique("Secret Card Name");
        var phone = "+972501110017";
        var playerId = await NewCardAsync(admin, teamId, phone, cardName);
        var (_, userId, email) = await RegisterPlayerAsync();
        (await admin.PutAsJsonAsync($"/api/v1/users/{userId}/player", new { playerId })).EnsureSuccessStatusCode();
        (await admin.DeleteAsync(new Uri($"/api/v1/users/{userId}/player", UriKind.Relative))).EnsureSuccessStatusCode();

        // AuditEntryDto.UserId is the actor (the admin), not the target: filter by EntityId (the target user) instead.
        var audit = await admin.GetFromJsonAsync<AuditPage>(new Uri("/api/v1/audit?action=user.player&pageSize=100", UriKind.Relative));
        var entries = audit!.Items.Where(e => e.EntityId == userId.ToString()).ToList();

        Assert.Contains(entries, e => e.Action == "user.player.connected");
        Assert.Contains(entries, e => e.Action == "user.player.disconnected");
        foreach (var entry in entries)
        {
            var details = entry.Details ?? string.Empty;
            Assert.DoesNotContain(cardName, details, StringComparison.Ordinal);
            Assert.DoesNotContain(phone, details, StringComparison.Ordinal);
            Assert.DoesNotContain(email, details, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(playerId.ToString(), details, StringComparison.OrdinalIgnoreCase);
        }
    }

    // ---- Regression: the sign-in/profile JSON shape never changes ----

    [Fact]
    public async Task SignInAndProfile_JsonShape_IsUnchanged()
    {
        var client = factory.CreateClient();
        var email = $"{Unique("shapepin")}@courtside.test";
        var register = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "Shape Pin", email, password = "Original-Pass-2026", acceptedPrivacyPolicy = true });
        register.EnsureSuccessStatusCode();

        using var registerJson = JsonDocument.Parse(await register.Content.ReadAsStringAsync());
        AssertAuthResponseShape(registerJson.RootElement);

        var token = (await register.Content.ReadFromJsonAsync<AuthBody>())!.AccessToken;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Original-Pass-2026" });
        using var loginJson = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        AssertAuthResponseShape(loginJson.RootElement);

        var me = await client.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative));
        using var meJson = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        AssertUserDtoShape(meJson.RootElement);
    }

    private static void AssertAuthResponseShape(JsonElement root)
    {
        var topLevel = root.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(["accessToken", "accessTokenExpiresAt", "user"], topLevel);
        AssertUserDtoShape(root.GetProperty("user"));
    }

    /// <summary>Exactly <see cref="Courtside.Core.Dtos.UserDto"/>'s properties: no isSharedDemo, no player, nothing extra.</summary>
    private static void AssertUserDtoShape(JsonElement user)
    {
        var properties = user.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(["email", "fullName", "id", "isActive", "phone", "role"], properties);
    }

    /// <summary>A Player row with no team at all: possible only by inserting directly, since the roster API always adds to a team.</summary>
    private async Task<Guid> InsertTeamlessPlayerAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var player = new Player
        {
            Id = Guid.CreateVersion7(),
            FullName = "Orphan Card",
            PhoneE164 = "+972501110099",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        db.Players.Add(player);
        await db.SaveChangesAsync();
        return player.Id;
    }
}
