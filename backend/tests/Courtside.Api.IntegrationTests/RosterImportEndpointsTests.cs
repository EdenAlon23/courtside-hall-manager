using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Courtside.Api.IntegrationTests;

/// <summary>The CSV roster import endpoint (C3): <c>docs/api-contracts/roster-import.md</c>.</summary>
[Collection(nameof(ApiTestGroup))]
public sealed class RosterImportEndpointsTests(CourtsideApiFactory factory)
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private sealed record TeamBody(Guid Id);

    private sealed record RosterBody(Guid PlayerId, string FullName, string PhoneE164, short? JerseyNumber, string Role, bool ConsentMessaging);

    private sealed record RowErrorBody(string Field, string Message);

    private sealed record RowBody(int Line, string FullName, string Phone, short? JerseyNumber, List<RowErrorBody> Errors);

    private sealed record ImportResultBody(bool DryRun, bool Saved, int TotalRows, int ValidRows, int ImportedCount, List<RowBody> Rows);

    private sealed record AuditEntry(long Id, Guid? UserId, string Action, string? EntityType, string? EntityId, string? Details);

    private sealed record AuditPage(List<AuditEntry> Items, int TotalCount);

    private static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid():N}"[..(prefix.Length + 9)];

    private static async Task<TeamBody> CreateTeamAsync(HttpClient client) =>
        (await (await client.PostAsJsonAsync("/api/v1/teams", new { name = UniqueName("יבוא"), ageGroup = "U14", color = "#22C55E", isActive = true }))
            .Content.ReadFromJsonAsync<TeamBody>())!;

    private static MultipartFormDataContent RosterForm(byte[] csvBytes, bool? privacyNoticeGiven = true, bool includeFile = true, string fileName = "roster.csv")
    {
        var content = new MultipartFormDataContent();
        if (includeFile)
        {
            var file = new ByteArrayContent(csvBytes);
            file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
            content.Add(file, "file", fileName);
        }
        if (privacyNoticeGiven is { } value)
        {
            content.Add(new StringContent(value ? "true" : "false"), "privacyNoticeGiven");
        }
        return content;
    }

    private static byte[] Csv(string text) => Encoding.UTF8.GetBytes(text);

    private static Uri ImportUri(Guid teamId, bool dryRun) => new($"/api/v1/teams/{teamId}/players/import?dryRun={(dryRun ? "true" : "false")}", UriKind.Relative);

    private static async Task<Dictionary<string, string[]>> ErrorsOf(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("errors").Deserialize<Dictionary<string, string[]>>(Web)!;
    }

    [Fact]
    public async Task DryRun_ChecksEverythingAndSavesNothing_ThenARealImportSaves()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var csv = Csv("full name,phone,jersey number\nנועה כהן,501234567,7\nדן לוי,0541112233,\n");

        var dryRun = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(csv));
        Assert.Equal(HttpStatusCode.OK, dryRun.StatusCode);
        var dryResult = (await dryRun.Content.ReadFromJsonAsync<ImportResultBody>())!;
        Assert.True(dryResult.DryRun);
        Assert.False(dryResult.Saved);
        Assert.Equal(2, dryResult.TotalRows);
        Assert.Equal(2, dryResult.ValidRows);
        Assert.Equal(0, dryResult.ImportedCount);
        Assert.All(dryResult.Rows, r => Assert.Empty(r.Errors));

        var emptyRoster = await coach.GetFromJsonAsync<List<RosterBody>>(new Uri($"/api/v1/teams/{team.Id}/players", UriKind.Relative));
        Assert.Empty(emptyRoster!);

        var real = await coach.PostAsync(ImportUri(team.Id, dryRun: false), RosterForm(csv));
        Assert.Equal(HttpStatusCode.OK, real.StatusCode);
        var realResult = (await real.Content.ReadFromJsonAsync<ImportResultBody>())!;
        Assert.False(realResult.DryRun);
        Assert.True(realResult.Saved);
        Assert.Equal(2, realResult.ImportedCount);

        var roster = await coach.GetFromJsonAsync<List<RosterBody>>(new Uri($"/api/v1/teams/{team.Id}/players", UriKind.Relative));
        Assert.Equal(2, roster!.Count);
        var noa = Assert.Single(roster, p => p.FullName == "נועה כהן");
        Assert.Equal("+972501234567", noa.PhoneE164); // Excel drops the leading zero
        Assert.Equal((short)7, noa.JerseyNumber);
        Assert.Equal("Player", noa.Role);
        Assert.False(noa.ConsentMessaging); // rule 5: imported players start with no consent
        var dan = Assert.Single(roster, p => p.FullName == "דן לוי");
        Assert.Null(dan.JerseyNumber);
    }

    [Fact]
    public async Task AllOrNothing_OneBadRowBlocksTheWholeSave()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var csv = Csv("full name,phone\nTov Levi,0501234567\nRa Cohen,12\n");

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: false), RosterForm(csv));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<ImportResultBody>())!;
        Assert.False(result.Saved);
        Assert.Equal(0, result.ImportedCount);
        Assert.Equal(1, result.ValidRows);
        Assert.Equal(2, result.TotalRows);
        Assert.Contains(result.Rows, r => r.FullName == "Ra Cohen" && r.Errors.Any(e => e.Field == "phone"));

        var roster = await coach.GetFromJsonAsync<List<RosterBody>>(new Uri($"/api/v1/teams/{team.Id}/players", UriKind.Relative));
        Assert.Empty(roster!); // the good row was not saved either
    }

    [Fact]
    public async Task Roles_Anonymous401_Player403_OtherCoach404_AdminAndOwningCoach200()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var player = await factory.LoginAsAsync("Player");
        var otherCoach = await factory.NewCoachAsync();
        var admin = await factory.LoginAsAsync("Admin");
        var csv = Csv("full name,phone\nX Y,0501234567\n");

        var anonymous = await factory.CreateClient().PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(csv));
        var byPlayer = await player.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(csv));
        var byOtherCoach = await otherCoach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(csv));
        var byAdmin = await admin.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(csv));
        var byOwningCoach = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(csv));

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byPlayer.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byOtherCoach.StatusCode);
        Assert.Equal(HttpStatusCode.OK, byAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, byOwningCoach.StatusCode);
    }

    [Fact]
    public async Task MissingFile_Is400_WithFileErrorKey()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm([], includeFile: false));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("file", (await ErrorsOf(response)).Keys);
    }

    [Fact]
    public async Task FileOverSixtyFourKb_Is400_WithFileErrorKey()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        // Over the contract's 64 KB limit, but comfortably under the controller's hard request-size ceiling.
        var filler = new string('א', 70_000);
        var csv = Csv($"full name,phone,guardian name\nX Y,0501234567,{filler}\n");

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(csv));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("file", (await ErrorsOf(response)).Keys);
    }

    [Fact]
    public async Task NotUtf8_Is400_WithFileErrorKey()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        byte[] invalid = [.. "full name,phone\n"u8.ToArray(), 0xFF, 0xFE, .. "X,0501234567\n"u8.ToArray()];

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(invalid));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("file", (await ErrorsOf(response)).Keys);
    }

    [Fact]
    public async Task NoPlayerRows_Is400_WithFileErrorKey()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(Csv("full name,phone\n")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("file", (await ErrorsOf(response)).Keys);
    }

    [Fact]
    public async Task OverOneHundredRows_Is400_WithFileErrorKey()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var sb = new StringBuilder("full name,phone\n");
        for (var i = 0; i < 101; i++)
        {
            sb.Append("Player ").Append(i).Append(",050123").Append(i.ToString("D4", CultureInfo.InvariantCulture)).Append('\n');
        }

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(Csv(sb.ToString())));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("file", (await ErrorsOf(response)).Keys);
    }

    [Theory]
    [InlineData("phone\nx,0501234567\n")] // full name column missing
    [InlineData("full name\nx,0501234567\n")] // phone column missing
    [InlineData("full name,full name,phone\nx,y,0501234567\n")] // full name column duplicated
    public async Task MissingOrDuplicateRequiredColumn_Is400_WithFileErrorKey(string csvText)
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(Csv(csvText)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("file", (await ErrorsOf(response)).Keys);
    }

    [Fact]
    public async Task DuplicateRow_WithinTheFile_ErrorsOnTheLaterRow()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var csv = Csv("full name,phone\nDan Levi,0501234567\nDan Levi,0501234567\n");

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(csv));

        var result = (await response.Content.ReadFromJsonAsync<ImportResultBody>())!;
        Assert.Empty(result.Rows[0].Errors);
        Assert.Contains(result.Rows[1].Errors, e => e.Field == "fullName");
    }

    [Fact]
    public async Task DuplicateRow_AgainstTheExistingRoster_ErrorsOnFullName()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var add = await coach.PostAsJsonAsync($"/api/v1/teams/{team.Id}/players",
            new { fullName = "Dan Levi", phone = "0501234567", role = "Player", privacyNoticeGiven = true });
        add.EnsureSuccessStatusCode();

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(Csv("full name,phone\nDan Levi,0501234567\n")));

        var result = (await response.Content.ReadFromJsonAsync<ImportResultBody>())!;
        Assert.Contains(result.Rows[0].Errors, e => e.Field == "fullName");
    }

    [Fact]
    public async Task SiblingsSharingOnePhone_AreAllowed()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var csv = Csv("full name,phone\nDan Levi,0501234567\nNoa Levi,0501234567\n");

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(csv));

        var result = (await response.Content.ReadFromJsonAsync<ImportResultBody>())!;
        Assert.All(result.Rows, r => Assert.Empty(r.Errors));
        Assert.Equal(2, result.ValidRows);
    }

    [Fact]
    public async Task PrivacyNoticeNotConfirmed_WhenNotDryRun_Is400_WithPrivacyErrorKey()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var csv = Csv("full name,phone\nDan Levi,0501234567\n");

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: false), RosterForm(csv, privacyNoticeGiven: false));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("privacyNoticeGiven", (await ErrorsOf(response)).Keys);
    }

    [Fact]
    public async Task DryRun_WithoutPrivacyNoticeGiven_Is200_NotARequiredNoticeBadRequest()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var csv = Csv("full name,phone\nDan Levi,0501234567\n");

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(csv, privacyNoticeGiven: false));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<ImportResultBody>())!;
        Assert.True(result.DryRun);
        Assert.False(result.Saved);
        Assert.All(result.Rows, r => Assert.Empty(r.Errors));
    }

    [Fact]
    public async Task MissingTeam_Is404_EvenWhenTheFileItselfIsInvalid()
    {
        // 404 (team existence/authorization) must win over a 400 about the file, for a caller who may not even
        // manage the team: it must never learn the file was rejected (or anything else) before learning the team
        // does not exist / is not theirs.
        var coach = await factory.LoginAsAsync("Coach");

        var missingFile = await coach.PostAsync(ImportUri(Guid.NewGuid(), dryRun: true), RosterForm([], includeFile: false));
        var tooLarge = await coach.PostAsync(ImportUri(Guid.NewGuid(), dryRun: true),
            RosterForm(Csv($"full name,phone,guardian name\nX Y,0501234567,{new string('א', 70_000)}\n")));
        var noPrivacyNotice = await coach.PostAsync(ImportUri(Guid.NewGuid(), dryRun: false),
            RosterForm(Csv("full name,phone\nDan Levi,0501234567\n"), privacyNoticeGiven: false));

        Assert.Equal(HttpStatusCode.NotFound, missingFile.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, tooLarge.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, noPrivacyNotice.StatusCode);
    }

    [Fact]
    public async Task FileOverTheLimitButWithinOneMegabyteSlack_Is400_WithFileErrorKey_NotA413()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        // ~800 KB: over the contract's 64 KB limit, but well inside the 1 MB slack the endpoint must still receive
        // and answer with a structured 400 (only a file over limit+1MB may fall through to a bare 413).
        var filler = new string('א', 400_000);
        var csv = Csv($"full name,phone,guardian name\nX Y,0501234567,{filler}\n");

        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(csv));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("file", (await ErrorsOf(response)).Keys);
    }

    [Fact]
    public async Task DuplicatePhoneFormats_LeadingZeroOrNot_AreDetectedAsTheSamePerson()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var add = await coach.PostAsJsonAsync($"/api/v1/teams/{team.Id}/players",
            new { fullName = "Dan Levi", phone = "0501234567", role = "Player", privacyNoticeGiven = true });
        add.EnsureSuccessStatusCode();

        // Same name, same phone, but without the leading zero Excel drops - must still be caught as a duplicate.
        var response = await coach.PostAsync(ImportUri(team.Id, dryRun: true), RosterForm(Csv("full name,phone\nDan Levi,501234567\n")));

        var result = (await response.Content.ReadFromJsonAsync<ImportResultBody>())!;
        Assert.Contains(result.Rows[0].Errors, e => e.Field == "fullName");
    }

    [Fact]
    public async Task ConcurrentRealImports_SameJerseyNumber_ExactlyOneSaves_AndNoneFailsWith500()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        // Concurrent single-row imports race for one jersey number. A loser is stopped either by the database's unique
        // index on (TeamId, JerseyNumber), as a 409, or by the validation when the winner has already saved, as a 200
        // with a row error. Timing decides which, so the test accepts both and checks what must always hold.
        var csvs = Enumerable.Range(0, 20)
            .Select(i => Csv($"full name,phone,jersey number\nRacer {i},050555{i:D4},7\n"))
            .ToList();

        var responses = await Task.WhenAll(csvs.Select(csv => coach.PostAsync(ImportUri(team.Id, dryRun: false), RosterForm(csv))));

        // Never a 500.
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict));
        var okBodies = new List<ImportResultBody>();
        foreach (var ok in responses.Where(r => r.StatusCode == HttpStatusCode.OK))
        {
            okBodies.Add((await ok.Content.ReadFromJsonAsync<ImportResultBody>())!);
        }
        // Exactly one request actually saved a player; any other 200 only reflects the duplicate-jersey validation
        // error, not a second successful save (no row was persisted for it).
        Assert.Single(okBodies, b => b.Saved);
        Assert.All(okBodies.Where(b => !b.Saved), b => Assert.Equal(0, b.ImportedCount));

        var roster = await coach.GetFromJsonAsync<List<RosterBody>>(new Uri($"/api/v1/teams/{team.Id}/players", UriKind.Relative));
        // Only the winner's single player was saved - nothing from any losing file leaked in (no partial commit).
        Assert.Single(roster!);
        Assert.Equal((short)7, roster!.Single().JerseyNumber);
    }

    [Fact]
    public async Task SavedImport_IsAuditedWithTeamAndCountOnly_NoNamesOrPhones()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        const string fullName = "חשאי בדיקה";
        const string phone = "0501239876";
        var csv = Csv($"full name,phone\n{fullName},{phone}\n");

        (await coach.PostAsync(ImportUri(team.Id, dryRun: false), RosterForm(csv))).EnsureSuccessStatusCode();

        var admin = await factory.LoginAsAsync("Admin");
        var page = await admin.GetFromJsonAsync<AuditPage>(new Uri("/api/v1/audit?action=roster.imported&pageSize=100", UriKind.Relative));
        var entry = Assert.Single(page!.Items, e => e.EntityId == team.Id.ToString());

        Assert.NotNull(entry.Details);
        Assert.Contains("count", entry.Details, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(fullName, entry.Details, StringComparison.Ordinal);
        Assert.DoesNotContain(phone, entry.Details, StringComparison.Ordinal);
        Assert.DoesNotContain("+972501239876", entry.Details, StringComparison.Ordinal);
    }
}
