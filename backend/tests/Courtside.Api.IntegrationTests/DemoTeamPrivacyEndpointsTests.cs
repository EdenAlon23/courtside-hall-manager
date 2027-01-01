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

/// <summary>
/// docs/api-contracts/demo-privacy.md: whatever a demo account can read, anyone can. The checks search the raw JSON for
/// the real person's details, so a field nobody thought of fails them too.
/// </summary>
[Collection(nameof(ApiTestGroup))]
public sealed class DemoTeamPrivacyEndpointsTests(CourtsideApiFactory factory)
{
    private const string DemoDomain = "@courtside.demo";
    private const string DemoTeamName = "הפועל נוער (דמו)";
    private static readonly string[] AllChannels = ["Sms", "WhatsApp", "Email", "InApp"];
    private static readonly string[] InApp = ["InApp"];
    private static readonly string[] HiddenFields = ["email", "birthDate", "guardianName", "guardianPhoneE164"];

    /// <summary>A player with a marker in every text, and phones that appear nowhere else. Digits only: JSON escapes the plus sign.</summary>
    private sealed record Person(Guid Id, string Marker, string Phone, string GuardianPhone)
    {
        public string Email => $"{Marker}@example.test";

        /// <summary>Everything that says how to reach the person or their parent, or when they were born.</summary>
        public string[] ContactDetails => [Phone, GuardianPhone, Email, $"{Marker} parent", "2011-03-04"];
    }

    /// <summary>A real coach's team with a player, a practice, a game and a message.</summary>
    private sealed record RealTeam(HttpClient Coach, Guid CoachId, string CoachPhone, Guid Id, string Name, Person Player, Guid EventId, Guid GameId, Guid MessageId);

    private async Task<T> InDbAsync<T>(Func<CourtsideDbContext, Task<T>> work)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
        var result = await work(db);
        await db.SaveChangesAsync();
        return result;
    }

    private static string NewMarker() => $"zq{Guid.NewGuid():N}"[..14];

    private static string Local(string phone) => $"0{phone[3..]}";

    private static string RandomPhone(string prefix) =>
        prefix + Random.Shared.Next(0, (int)Math.Pow(10, 12 - prefix.Length)).ToString(CultureInfo.InvariantCulture).PadLeft(12 - prefix.Length, '0');

    /// <summary>A fictional player has only what the seeder gives one: no e-mail or birth date, and a guardian with a demo number.</summary>
    private Task<Person> AddPersonAsync(Guid teamId, bool fictional = false, Guid? userId = null) => InDbAsync(db =>
    {
        var now = DateTimeOffset.UtcNow;
        var person = new Person(Guid.CreateVersion7(), NewMarker(), RandomPhone(fictional ? "972500000" : "97252"), RandomPhone(fictional ? "972500000" : "97254"));
        db.Add(new Player
        {
            Id = person.Id,
            FullName = $"{person.Marker} player",
            PhoneE164 = $"+{person.Phone}",
            Email = fictional ? null : person.Email,
            BirthDate = fictional ? null : new DateOnly(2011, 3, 4),
            GuardianName = $"{person.Marker} parent",
            GuardianPhoneE164 = $"+{person.GuardianPhone}",
            ConsentMessaging = true,
            UserId = userId,
            CreatedAt = now,
            UpdatedAt = now,
        });
        db.Add(new TeamMember { TeamId = teamId, PlayerId = person.Id, JoinedAt = now });
        return Task.FromResult(person);
    });

    private async Task<RealTeam> NewRealTeamAsync()
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        var coach = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        var marker = NewMarker();
        var coachPhone = RandomPhone("97253");
        var (coachId, teamId) = await InDbAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == email);
            (user.FullName, user.PhoneE164) = ($"{marker} coach", $"+{coachPhone}");
            var team = new Team { Id = Guid.CreateVersion7(), Name = $"{marker} team", CoachUserId = user.Id, IsActive = true, CreatedAt = DateTimeOffset.UtcNow };
            db.Add(team);
            return (user.Id, team.Id);
        });
        var player = await AddPersonAsync(teamId);
        var ev = await CreatedAsync(await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/events", EventBody(marker)));
        var game = await CreatedAsync(await coach.PostAsJsonAsync($"/api/v1/teams/{teamId}/games", GameBody(player.Id)));
        var message = await CreatedAsync(await coach.PostAsJsonAsync("/api/v1/messages", new { teamId, body = $"{marker} body", channels = AllChannels }));
        return new RealTeam(coach, coachId, coachPhone, teamId, $"{marker} team", player, ev, game, message);
    }

    private static object EventBody(string marker) =>
        new { type = "Practice", title = $"{marker} practice", startLocal = DateTime.UtcNow.Date.AddDays(3).AddHours(18).ToString("s", CultureInfo.InvariantCulture), durationMinutes = 90 };

    private static object GameBody(Guid playerId) =>
        new { playedOn = "2026-12-01", opponent = "x", teamScore = 4, opponentScore = 2, lines = new[] { new { playerId, minutes = 10, points = 4 } } };

    private static object PlayerBody(string name) => new { fullName = name, phone = "0521234567", consentMessaging = true };

    private static async Task<Guid> CreatedAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<string> GetAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(new Uri($"/api/v1/{path}", UriKind.Relative));
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{path}: {response.StatusCode} {text}");
        return text;
    }

    private static void AssertHasNone(string text, params string[] secrets) =>
        Assert.All(secrets, s => Assert.DoesNotContain(s, text, StringComparison.OrdinalIgnoreCase));

    private static JsonElement Entry(string roster, Guid playerId) =>
        JsonElement.Parse(roster).EnumerateArray().Single(p => p.GetProperty("playerId").GetGuid() == playerId);

    /// <summary>What happens when the real admin gives a demo team to a real coach.</summary>
    private Task<Guid> HandToRealCoachAsync(Guid teamId) => InDbAsync(async db => (await db.Teams.SingleAsync(t => t.Id == teamId)).CoachUserId =
        await db.Users.Where(u => u.Email == CourtsideApiFactory.HallAdminEmail).Select(u => u.Id).SingleAsync());

    private Task<Guid> AddDemoBookingAsync(Guid teamId, string demoUser, string text, DateTimeOffset start) => InDbAsync(async db =>
    {
        var now = DateTimeOffset.UtcNow;
        var court = new Court { Id = Guid.CreateVersion7(), Name = $"T-{Guid.NewGuid():N}"[..14], HourlyRate = 100m, SortOrder = 900, CreatedAt = now, UpdatedAt = now };
        var booking = new Booking
        {
            Id = Guid.CreateVersion7(),
            CourtId = court.Id,
            TeamId = teamId,
            BookedByUserId = await db.Users.Where(u => u.Email == demoUser + DemoDomain).Select(u => u.Id).SingleAsync(),
            StartUtc = start,
            EndUtc = start.AddHours(1),
            Status = BookingStatus.Confirmed,
            Price = 100m,
            Notes = $"{text} notes",
            CancellationReason = $"{text} reason",
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.AddRange(court, booking);
        return booking.Id;
    });

    private Task<Guid> DemoTeamIdAsync() => InDbAsync(db => db.Teams.Where(t => t.Name == DemoTeamName).Select(t => t.Id).SingleAsync());

    /// <summary>A demo team of the test's own, so that it never changes the seeded ones.</summary>
    private Task<Guid> NewDemoTeamAsync(string coach = "coach") => InDbAsync(async db =>
    {
        var coachId = await db.Users.Where(u => u.Email == coach + DemoDomain).Select(u => u.Id).SingleAsync();
        var team = new Team { Id = Guid.CreateVersion7(), Name = $"own {Guid.NewGuid():N}"[..18], CoachUserId = coachId, IsActive = true, CreatedAt = DateTimeOffset.UtcNow };
        db.Add(team);
        return team.Id;
    });

    [Fact]
    public async Task RealTeams_AreMissingFromEveryList_AndTheRealAdminStillSeesThem()
    {
        var real = await NewRealTeamAsync();
        var admin = await factory.LoginAsAsync("Admin");
        var demoTeamId = await DemoTeamIdAsync();
        string[] paths = ["teams", "teams/details?includeInactive=true", "teams/coaches", "messages", $"messages?teamId={real.Id}", "stats/twins", "events/mine", "me/home"];
        string[] secrets = [real.Name.Split(' ')[0], real.Player.Marker, real.Id.ToString(), real.CoachId.ToString(), real.CoachPhone, .. real.Player.ContactDetails[..4]];

        foreach (var role in new[] { "Admin", "Coach" })
        {
            var demo = await factory.LoginAsDemoAsync(role);
            foreach (var path in paths.Where(p => role == "Admin" || p != "teams/coaches"))
            {
                AssertHasNone(await GetAsync(demo, path), secrets);
            }
            foreach (var path in new[] { "teams", "teams/details", "stats/twins" })
            {
                Assert.Contains(demoTeamId.ToString(), await GetAsync(demo, path), StringComparison.Ordinal);
            }
        }
        foreach (var path in new[] { "teams", "teams/details", "teams/coaches", "messages", "stats/twins" })
        {
            Assert.Contains(real.Name.Split(' ')[0], await GetAsync(admin, path), StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Coach")]
    public async Task ARealTeam_Is404ById_ForReadingAndWriting(string role)
    {
        var real = await NewRealTeamAsync();
        var demo = await factory.LoginAsDemoAsync(role);
        var team = $"teams/{real.Id}";
        using var image = new MultipartFormDataContent { { new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]), "file", "a.png" } };
        using var csv = new MultipartFormDataContent { { new ByteArrayContent("fullName,phone\nA,0521234567"u8.ToArray()), "file", "a.csv" }, { new StringContent("true"), "privacyNoticeGiven" } };
        (HttpMethod Method, string Path, object? Body)[] requests =
        [
            (HttpMethod.Get, team, null),
            (HttpMethod.Get, $"{team}/image", null),
            (HttpMethod.Get, $"{team}/players", null),
            (HttpMethod.Get, $"{team}/events", null),
            (HttpMethod.Get, $"{team}/games", null),
            (HttpMethod.Get, $"{team}/rsvp-report?from=2026-12-01&to=2026-12-31", null),
            (HttpMethod.Get, $"events/{real.EventId}/rsvps", null),
            (HttpMethod.Get, $"messages/{real.MessageId}/recipients", null),
            (HttpMethod.Put, team, new { name = "pwn", color = "#000000", isActive = false }),
            (HttpMethod.Put, $"{team}/image", image),
            (HttpMethod.Delete, $"{team}/image", null),
            (HttpMethod.Post, $"{team}/players", new { fullName = "x", phone = "0521234567", role = "Player", privacyNoticeGiven = true }),
            (HttpMethod.Post, $"{team}/players/import?dryRun=true", csv),
            (HttpMethod.Put, $"{team}/players/{real.Player.Id}", PlayerBody("pwn")),
            (HttpMethod.Patch, $"{team}/players/{real.Player.Id}/membership", new { jerseyNumber = 1, role = "Player" }),
            (HttpMethod.Delete, $"{team}/players/{real.Player.Id}", null),
            (HttpMethod.Post, $"{team}/events", EventBody("pwn")),
            (HttpMethod.Put, $"events/{real.EventId}", EventBody("pwn")),
            (HttpMethod.Post, $"events/{real.EventId}/cancel", null),
            (HttpMethod.Put, $"events/{real.EventId}/rsvp", new { status = "Going" }),
            (HttpMethod.Post, $"{team}/games", GameBody(real.Player.Id)),
            (HttpMethod.Delete, $"{team}/games/{real.GameId}", null),
            (HttpMethod.Post, "messages", new { teamId = real.Id, body = "pwn", channels = InApp }),
            (HttpMethod.Post, "messages", new { playerIds = new[] { real.Player.Id }, body = "pwn", channels = InApp }),
            (HttpMethod.Post, "ai/messages/draft", new { teamId = real.Id, intent = "practice moved", tone = "Friendly" }),
            // Linking a real player to a demo team would show their card there.
            (HttpMethod.Post, $"teams/{await NewDemoTeamAsync()}/players", new { playerId = real.Player.Id, role = "Player" }),
        ];

        foreach (var (method, path, body) in requests)
        {
            using var request = new HttpRequestMessage(method, $"/api/v1/{path}") { Content = body is null ? null : body as HttpContent ?? JsonContent.Create(body) };
            var response = await demo.SendAsync(request);
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{method} {path}: {response.StatusCode} {text}");
            AssertHasNone(text, real.Name, real.Player.Marker, real.Player.Phone);
        }
        Assert.Contains($"{real.Player.Marker} player", await GetAsync(real.Coach, $"{team}/players"), StringComparison.Ordinal);
        Assert.DoesNotContain("pwn", await GetAsync(real.Coach, $"{team}/events"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RealAdminsAndCoaches_StillSeeEverything_AndCanChangeIt()
    {
        var real = await NewRealTeamAsync();
        foreach (var client in new[] { await factory.LoginAsAsync("Admin"), real.Coach })
        {
            var entry = Entry(await GetAsync(client, $"teams/{real.Id}/players"), real.Player.Id);
            Assert.Equal(
                (false, $"+{real.Player.Phone}", real.Player.Email, $"{real.Player.Marker} parent", $"+{real.Player.GuardianPhone}", "2011-03-04"),
                (entry.GetProperty("contactHidden").GetBoolean(), entry.GetProperty("phoneE164").GetString(), entry.GetProperty("email").GetString(),
                    entry.GetProperty("guardianName").GetString(), entry.GetProperty("guardianPhoneE164").GetString(), entry.GetProperty("birthDate").GetString()));

            Assert.Contains(real.Player.Email, await GetAsync(client, $"messages/{real.MessageId}/recipients"), StringComparison.Ordinal);
            await GetAsync(client, $"teams/{real.Id}/games");
            await GetAsync(client, $"events/{real.EventId}/rsvps");
            await CreatedAsync(await client.PostAsJsonAsync("/api/v1/messages", new { playerIds = new[] { real.Player.Id }, body = NewMarker(), channels = InApp }));
        }
        var update = await real.Coach.PutAsJsonAsync($"/api/v1/teams/{real.Id}/players/{real.Player.Id}", PlayerBody("Changed"));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
    }

    [Fact]
    public async Task OnlyDemoAccounts_AreOfferedAndAcceptedAsCoaches()
    {
        var real = await NewRealTeamAsync();
        var demo = await factory.LoginAsDemoAsync("Admin");
        var demoCoachId = await InDbAsync(db => db.Users.Where(u => u.Email == "coach" + DemoDomain).Select(u => u.Id).SingleAsync());
        static object Team(Guid? coachUserId) => new { name = $"c {Guid.NewGuid():N}"[..18], color = "#22C55E", isActive = true, coachUserId };

        var coaches = JsonElement.Parse(await GetAsync(demo, "teams/coaches")).EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).ToList();
        var demoStaff = await InDbAsync(db => db.Users.Where(u => u.Email.EndsWith(DemoDomain) && u.Role != UserRole.Player).Select(u => u.Id).ToListAsync());
        var refusedCreate = await demo.PostAsJsonAsync("/api/v1/teams", Team(real.CoachId));
        var own = await CreatedAsync(await demo.PostAsJsonAsync("/api/v1/teams", Team(null)));
        var refusedUpdate = await demo.PutAsJsonAsync($"/api/v1/teams/{own}", Team(real.CoachId));
        var given = await demo.PutAsJsonAsync($"/api/v1/teams/{own}", Team(demoCoachId));

        Assert.Equal(demoStaff.Order(), coaches.Order());
        foreach (var refused in new[] { refusedCreate, refusedUpdate })
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.True((await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("coachUserId", out _));
        }
        Assert.Equal(HttpStatusCode.OK, given.StatusCode);
    }

    [Fact]
    public async Task Messages_OnlyThoseADemoAccountSent_WithMaskedAddresses()
    {
        var teamId = await NewDemoTeamAsync();
        var player = await AddPersonAsync(teamId);
        var admin = await factory.LoginAsAsync("Admin");
        var demoCoach = await factory.LoginAsDemoAsync("Coach");
        var (fromReal, fromDemo, direct) = (NewMarker(), NewMarker(), NewMarker());

        var realId = await CreatedAsync(await admin.PostAsJsonAsync("/api/v1/messages", new { teamId, body = fromReal, channels = AllChannels }));
        var demoId = await CreatedAsync(await demoCoach.PostAsJsonAsync("/api/v1/messages", new { teamId, body = fromDemo, channels = AllChannels }));
        var directId = await CreatedAsync(await demoCoach.PostAsJsonAsync("/api/v1/messages", new { playerIds = new[] { player.Id }, body = direct, channels = AllChannels }));

        foreach (var demo in new[] { demoCoach, await factory.LoginAsDemoAsync("Admin") })
        {
            var all = await GetAsync(demo, "messages");
            var ofTeam = await GetAsync(demo, $"messages?teamId={teamId}");
            AssertHasNone(all + ofTeam, fromReal, "Hall Admin");
            Assert.Contains(fromDemo, all, StringComparison.Ordinal);
            Assert.Contains(direct, all, StringComparison.Ordinal);
            Assert.Contains(fromDemo, ofTeam, StringComparison.Ordinal);
            Assert.Equal(HttpStatusCode.NotFound, (await demo.GetAsync(new Uri($"/api/v1/messages/{realId}/recipients", UriKind.Relative))).StatusCode);
            foreach (var id in new[] { demoId, directId })
            {
                var details = await GetAsync(demo, $"messages/{id}/recipients");
                AssertHasNone(details, player.ContactDetails);
                var email = JsonElement.Parse(details).EnumerateArray().Single(r => r.GetProperty("channel").GetString() == "Email");
                Assert.Equal("z***@***", email.GetProperty("destination").GetString());
            }
        }
        // The team was handed to a real coach: its messages are a real team's now.
        await HandToRealCoachAsync(teamId);
        AssertHasNone(await GetAsync(demoCoach, "messages"), fromDemo);
        Assert.Equal(HttpStatusCode.NotFound, (await demoCoach.GetAsync(new Uri($"/api/v1/messages/{demoId}/recipients", UriKind.Relative))).StatusCode);
        Assert.Contains(fromReal, await GetAsync(admin, "messages"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARealNumberOnADemoTeam_IsHiddenInEveryRosterReply_AndCannotBeChanged()
    {
        var real = await NewRealTeamAsync();
        var teamId = await NewDemoTeamAsync();
        var person = await AddPersonAsync(teamId);
        var fictional = await AddPersonAsync(teamId, fictional: true);
        await InDbAsync(db => Task.FromResult(db.Add(new TeamMember { TeamId = real.Id, PlayerId = person.Id, JoinedAt = DateTimeOffset.UtcNow })));
        var players = $"/api/v1/teams/{teamId}/players";

        foreach (var role in new[] { "Coach", "Admin" })
        {
            var demo = await factory.LoginAsDemoAsync(role);
            var roster = await GetAsync(demo, $"teams/{teamId}/players");
            var patch = await demo.PatchAsJsonAsync($"{players}/{person.Id}/membership", new { jerseyNumber = 7, role = "Captain" });
            var patched = await patch.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
            foreach (var (text, entry) in new[] { (roster, Entry(roster, person.Id)), (patched, JsonElement.Parse(patched)) })
            {
                AssertHasNone(text, [.. person.ContactDetails[..4], real.Name]);
                Assert.True(entry.GetProperty("contactHidden").GetBoolean());
                Assert.Equal($"+{person.Phone[..5]}***{person.Phone[^4..]}", entry.GetProperty("phoneE164").GetString());
                Assert.All(HiddenFields, f => Assert.Equal(JsonValueKind.Null, entry.GetProperty(f).ValueKind));
            }
            var open = Entry(roster, fictional.Id);
            Assert.Equal((false, $"+{fictional.Phone}", $"+{fictional.GuardianPhone}", $"{fictional.Marker} parent"),
                (open.GetProperty("contactHidden").GetBoolean(), open.GetProperty("phoneE164").GetString(),
                    open.GetProperty("guardianPhoneE164").GetString(), open.GetProperty("guardianName").GetString()));

            foreach (var (language, title) in new[] { ("en", "The demo account can't change the details of players that other people added."), ("he", null) })
            {
                using var request = new HttpRequestMessage(HttpMethod.Put, $"{players}/{person.Id}") { Content = JsonContent.Create(PlayerBody("pwn")) };
                request.Headers.AcceptLanguage.ParseAdd(language);
                var refused = await demo.SendAsync(request);
                var text = (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString()!;
                Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
                if (title is not null)
                {
                    Assert.Equal(title, text);
                }
                else
                {
                    Assert.DoesNotMatch("[A-Za-z]", text);
                }
            }
            Assert.Equal(HttpStatusCode.OK, (await demo.PutAsJsonAsync($"{players}/{fictional.Id}",
                new { fullName = "ok", phone = Local(fictional.Phone), guardianName = $"{fictional.Marker} parent", guardianPhone = Local(fictional.GuardianPhone), consentMessaging = true })).StatusCode);
        }

        var admin = await factory.LoginAsAsync("Admin");
        var seen = Entry(await GetAsync(admin, $"teams/{teamId}/players"), person.Id);
        Assert.Equal((false, $"+{person.Phone}", $"{person.Marker} player"),
            (seen.GetProperty("contactHidden").GetBoolean(), seen.GetProperty("phoneE164").GetString(), seen.GetProperty("fullName").GetString()));
        Assert.Contains(real.Name, seen.GetRawText(), StringComparison.Ordinal);
        var demoCoach = await factory.LoginAsDemoAsync("Coach");
        // Adding someone with a real number: the reply is a roster entry too.
        var added = await demoCoach.PostAsJsonAsync(players, new { fullName = "New", phone = "0529876543", email = "new@example.test", role = "Player", privacyNoticeGiven = true });
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        Assert.True((await added.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("contactHidden").GetBoolean());
        AssertHasNone(await added.Content.ReadAsStringAsync(), "529876543", "new@example.test");
        // A player who is already on a demo team can join another one.
        var linked = await demoCoach.PostAsJsonAsync($"/api/v1/teams/{await NewDemoTeamAsync()}/players", new { playerId = person.Id, role = "Player" });
        Assert.Equal(HttpStatusCode.Created, linked.StatusCode);
        AssertHasNone(await linked.Content.ReadAsStringAsync(), [.. person.ContactDetails, real.Name]);
        Assert.Equal(HttpStatusCode.NoContent, (await demoCoach.DeleteAsync(new Uri($"{players}/{person.Id}", UriKind.Relative))).StatusCode);
    }

    /// <summary>"Already on the team" for the right name and number would let a visitor guess the digits the mask leaves out.</summary>
    [Fact]
    public async Task DuplicateChecks_DoNotConfirmAHiddenNumber()
    {
        var teamId = await NewDemoTeamAsync();
        var (hidden, fictional) = (await AddPersonAsync(teamId), await AddPersonAsync(teamId, fictional: true));
        var (demo, admin) = (await factory.LoginAsDemoAsync("Coach"), await factory.LoginAsAsync("Admin"));

        async Task<int> ImportErrorsAsync(HttpClient client, Person person)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes($"full name,phone\n{person.Marker} player,{Local(person.Phone)}\n");
            using var form = new MultipartFormDataContent { { new ByteArrayContent(bytes), "file", "a.csv" }, { new StringContent("true"), "privacyNoticeGiven" } };
            var response = await client.PostAsync(new Uri($"/api/v1/teams/{teamId}/players/import?dryRun=true", UriKind.Relative), form);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rows")[0].GetProperty("errors").GetArrayLength();
        }

        async Task<HttpStatusCode> AddAsync(HttpClient client, Person person) => (await client.PostAsJsonAsync($"/api/v1/teams/{teamId}/players",
            new { fullName = $"{person.Marker} player", phone = Local(person.Phone), role = "Player", privacyNoticeGiven = true })).StatusCode;

        Assert.Equal((0, 1), (await ImportErrorsAsync(demo, hidden), await ImportErrorsAsync(demo, fictional)));
        Assert.Equal((1, 1), (await ImportErrorsAsync(admin, hidden), await ImportErrorsAsync(admin, fictional)));
        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.Conflict), (await AddAsync(admin, hidden), await AddAsync(demo, fictional)));
        Assert.Equal(HttpStatusCode.Created, await AddAsync(demo, hidden));
    }

    [Fact]
    public async Task ABookingOfARealTeam_CountsAsARealPersons_AlsoWhenADemoAccountMadeIt()
    {
        var real = await NewRealTeamAsync();
        var (ofReal, ofDemo) = (NewMarker(), NewMarker());
        var start = DateTimeOffset.UtcNow.AddDays(306);
        var realTeams = await AddDemoBookingAsync(real.Id, "admin", ofReal, start);
        var demoTeams = await AddDemoBookingAsync(await NewDemoTeamAsync(), "coach", ofDemo, start);
        var demo = await factory.LoginAsDemoAsync("Admin");
        var list = await GetAsync(demo, string.Create(CultureInfo.InvariantCulture, $"bookings?from={start.AddHours(-3).UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}&to={start.AddHours(3).UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}"));

        var rows = JsonElement.Parse(list).EnumerateArray().ToDictionary(b => b.GetProperty("id").GetGuid());
        foreach (var row in new[] { rows[realTeams], JsonElement.Parse(await GetAsync(demo, $"bookings/{realTeams}")).GetProperty("booking") })
        {
            AssertHasNone(row.GetRawText(), ofReal, "(דמו)");
            Assert.Equal((Guid.Empty, false), (row.GetProperty("bookedByUserId").GetGuid(), row.GetProperty("canEdit").GetBoolean()));
        }
        Assert.Equal(($"{ofDemo} notes", true), (rows[demoTeams].GetProperty("notes").GetString(), rows[demoTeams].GetProperty("canEdit").GetBoolean()));
        Assert.Equal(HttpStatusCode.Forbidden, (await demo.PostAsJsonAsync($"/api/v1/bookings/{realTeams}/cancel", new { reason = "pwn" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await demo.PostAsJsonAsync($"/api/v1/bookings/{realTeams}/payments", new { amount = 5m, method = "Cash" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await demo.PostAsJsonAsync($"/api/v1/bookings/{demoTeams}/cancel", new { reason = "x" })).StatusCode);
        // The real coach sees who booked, and may change it.
        Assert.Contains($"{ofReal} notes", await GetAsync(real.Coach, $"bookings/{realTeams}"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await real.Coach.PostAsJsonAsync($"/api/v1/bookings/{realTeams}/cancel", new { reason = "x" })).StatusCode);
    }

    [Fact]
    public async Task ADemoBookingForADemoTeam_ComesBackOpen()
    {
        var (teamId, demo) = (await NewDemoTeamAsync(), await factory.LoginAsDemoAsync("Coach"));
        var seeded = await AddDemoBookingAsync(teamId, "coach", "x", DateTimeOffset.UtcNow.AddDays(307));
        var courtId = await InDbAsync(db => db.Bookings.Where(b => b.Id == seeded).Select(b => b.CourtId).SingleAsync());

        var response = await demo.PostAsJsonAsync("/api/v1/bookings",
            new { courtId, teamId, startLocal = DateTime.UtcNow.Date.AddDays(309).AddHours(10).ToString("s", CultureInfo.InvariantCulture), durationMinutes = 60, notes = "mine" });

        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, text);
        Assert.Equal(("mine", true), (JsonElement.Parse(text).GetProperty("notes").GetString(), JsonElement.Parse(text).GetProperty("canEdit").GetBoolean()));
    }

    [Fact]
    public async Task ACardConnectedToAnAccount_CannotBeChangedByADemoAccount()
    {
        var real = await NewRealTeamAsync();
        var teamId = await NewDemoTeamAsync();
        var person = await AddPersonAsync(teamId, fictional: true, userId: real.CoachId);
        var body = new { fullName = "Changed", phone = Local(person.Phone), consentMessaging = true };
        foreach (var role in new[] { "Coach", "Admin" })
        {
            var demo = await factory.LoginAsDemoAsync(role);
            demo.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
            var refused = await demo.PutAsJsonAsync($"/api/v1/teams/{teamId}/players/{person.Id}", body);
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Contains("change the details of players that other people added.", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
        Assert.Equal($"{person.Marker} player", await InDbAsync(db => db.Players.Where(p => p.Id == person.Id).Select(p => p.FullName).SingleAsync()));

        var admin = await factory.LoginAsAsync("Admin");
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/v1/teams/{teamId}/players/{person.Id}", body)).StatusCode);
    }

    [Fact]
    public async Task TheExport_MasksTheDemoPlayersCard_AndKeepsARealPlayersWhole()
    {
        var real = await NewRealTeamAsync();
        var demo = await factory.LoginAsDemoAsync("Player");
        var before = JsonElement.Parse(await GetAsync(demo, "me/data")).GetProperty("playerCards")[0];
        Assert.Equal("+972500000003", before.GetProperty("phone").GetString());
        var (cardId, marker, phone) = (before.GetProperty("id").GetGuid(), NewMarker(), RandomPhone("97252"));

        Task SetAsync(string phoneE164, string? email, DateOnly? birthDate, string? guardian) => InDbAsync(async db =>
        {
            var card = await db.Players.SingleAsync(p => p.Id == cardId);
            (card.PhoneE164, card.Email, card.BirthDate, card.GuardianName) = (phoneE164, email, birthDate, guardian);
            return card;
        });

        await SetAsync($"+{phone}", $"{marker}@example.test", new DateOnly(2011, 3, 4), $"{marker} parent");
        try
        {
            var text = await GetAsync(demo, "me/data");
            AssertHasNone(text, phone, marker, "2011-03-04");
            Assert.Equal($"+{phone[..5]}***{phone[^4..]}", JsonElement.Parse(text).GetProperty("playerCards")[0].GetProperty("phone").GetString());
        }
        finally
        {
            await SetAsync("+972500000003", null, null, null);
        }

        await InDbAsync(async db => (await db.Players.SingleAsync(p => p.Id == real.Player.Id)).UserId = real.CoachId);
        var own = await GetAsync(real.Coach, "me/data");
        Assert.All(real.Player.ContactDetails, d => Assert.Contains(d, own, StringComparison.Ordinal));
        Assert.Contains($"{real.Player.Marker} parent", own, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheExport_LeavesOutWhatADemoAccountWroteForATeamThatIsRealNow()
    {
        var teamId = await NewDemoTeamAsync();
        var player = await AddPersonAsync(teamId);
        var demo = await factory.LoginAsDemoAsync("Coach");
        var (toTeam, direct, booking) = (NewMarker(), NewMarker(), NewMarker());
        await CreatedAsync(await demo.PostAsJsonAsync("/api/v1/messages", new { teamId, body = toTeam, channels = InApp }));
        await CreatedAsync(await demo.PostAsJsonAsync("/api/v1/messages", new { playerIds = new[] { player.Id }, body = direct, channels = InApp }));
        await AddDemoBookingAsync(teamId, "coach", booking, DateTimeOffset.UtcNow.AddDays(308));

        var before = await GetAsync(demo, "me/data");
        await HandToRealCoachAsync(teamId);
        var after = await GetAsync(demo, "me/data");

        Assert.All(new[] { toTeam, direct, booking }, m => Assert.Contains(m, before, StringComparison.Ordinal));
        Assert.Contains(direct, after, StringComparison.Ordinal);
        AssertHasNone(after, toTeam, booking);
    }

    [Fact]
    public async Task DeliveryDetails_ListOnlyPlayersWhoAreOnADemoTeamNow()
    {
        var real = await NewRealTeamAsync();
        var teamId = await NewDemoTeamAsync();
        var (stays, leaves) = (await AddPersonAsync(teamId), await AddPersonAsync(teamId));
        var demo = await factory.LoginAsDemoAsync("Coach");
        var id = await CreatedAsync(await demo.PostAsJsonAsync("/api/v1/messages", new { teamId, body = NewMarker(), channels = InApp }));
        Assert.Contains(leaves.Marker, await GetAsync(demo, $"messages/{id}/recipients"), StringComparison.Ordinal);

        await InDbAsync(async db =>
        {
            db.Remove(await db.TeamMembers.SingleAsync(m => m.TeamId == teamId && m.PlayerId == leaves.Id));
            return db.Add(new TeamMember { TeamId = real.Id, PlayerId = leaves.Id, JoinedAt = DateTimeOffset.UtcNow });
        });

        var seen = await GetAsync(demo, $"messages/{id}/recipients");
        AssertHasNone(seen, leaves.Marker, leaves.Id.ToString());
        Assert.Contains(stays.Marker, seen, StringComparison.Ordinal);
        Assert.Contains(leaves.Marker, await GetAsync(await factory.LoginAsAsync("Admin"), $"messages/{id}/recipients"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDemoPlayer_SeesARealTeamTheyAreOn_WithoutPhones()
    {
        var real = await NewRealTeamAsync();
        var playerId = await InDbAsync(db => db.Players.Where(p => p.User!.Email == "player" + DemoDomain).Select(p => p.Id).SingleAsync());
        var demo = await factory.LoginAsDemoAsync("Player");
        await InDbAsync(db => Task.FromResult(db.Add(new TeamMember { TeamId = real.Id, PlayerId = playerId, JoinedAt = DateTimeOffset.UtcNow })));
        try
        {
            var details = await GetAsync(demo, "teams/details");
            Assert.Contains(real.Id.ToString(), details, StringComparison.Ordinal);
            var events = await GetAsync(demo, $"teams/{real.Id}/events");
            Assert.Contains(real.EventId.ToString(), events, StringComparison.Ordinal);
            var rest = await GetAsync(demo, "events/mine") + await GetAsync(demo, $"teams/{real.Id}") + await GetAsync(demo, $"teams/{real.Id}/games") + await GetAsync(demo, "stats/twins");
            AssertHasNone(details + events + rest, [real.CoachPhone, .. real.Player.ContactDetails]);
        }
        finally
        {
            await InDbAsync(async db => db.Remove(await db.TeamMembers.SingleAsync(m => m.TeamId == real.Id && m.PlayerId == playerId)));
        }
    }

    [Fact]
    public async Task TheAiBox_DoesNotKnowRealTeams()
    {
        var real = await NewRealTeamAsync();
        var body = new { text = $"מחר ב-20:00 לשעתיים במגרש 1 לקבוצת {real.Name}" };

        async Task<JsonElement> AskAsync(HttpClient client)
        {
            var response = await client.PostAsJsonAsync("/api/v1/ai/booking/parse", body);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("teamId");
        }

        Assert.Equal(JsonValueKind.Null, (await AskAsync(await factory.LoginAsDemoAsync("Admin"))).ValueKind);
        Assert.Equal(real.Id, (await AskAsync(real.Coach)).GetGuid());
    }

    [Fact]
    public async Task EverySeededPlayerAndDemoLogin_HasAFictionalNumber()
    {
        var phones = await InDbAsync(async db =>
        {
            var seeded = await db.Players.AsNoTracking().Where(p => p.FullName.EndsWith("(דמו)")).ToListAsync();
            Assert.Equal(8, seeded.Count);
            Assert.All(seeded, p => Assert.True(p.HasFictionalContact, p.PhoneE164));
            return seeded.Select(p => p.GuardianPhoneE164).OfType<string>().ToList();
        });
        phones.AddRange(Courtside.Data.Seed.DemoDataSeeder.DemoUsers.Select(u => u.Phone));

        Assert.Equal(4, phones.Count);
        Assert.All(phones, p => Assert.StartsWith(Player.FictionalPhonePrefix, p, StringComparison.Ordinal));
    }
}
