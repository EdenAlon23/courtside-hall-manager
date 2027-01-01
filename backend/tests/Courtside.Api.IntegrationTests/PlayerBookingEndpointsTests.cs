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

/// <summary>Anyone signed in can book (docs/api-contracts/player-booking.md): a player's own bookings, their limit, the preview and account deletion.</summary>
[Collection(nameof(ApiTestGroup))]
public sealed class PlayerBookingEndpointsTests(CourtsideApiFactory factory)
{
    private const string Bookings = "/api/v1/bookings";
    private const string Preview = "/api/v1/bookings/preview";
    private const string Password = "Another!Player2026";

    private sealed record BookingBody(Guid Id, Guid CourtId, Guid? TeamId, string Status, decimal Price, bool IsLateCancellation, DateTime StartLocal, bool CanEdit);

    private sealed record DetailsBody(BookingBody Booking);

    private sealed record HomeBody(List<BookingBody> TodayBookings);

    private sealed record PreviewBody(
        Guid CourtId, string CourtName, string Area, Guid? TeamId, string? TeamName, DateTime StartLocal, DateTime EndLocal, int DurationMinutes,
        decimal Price, string InitialStatus, bool IsAvailable, List<JsonElement> Alternatives);

    /// <summary>A hall-local time on a day that is far from the seeded demo bookings.</summary>
    private static DateTime At(int daysAhead, int hour) => DateTime.UtcNow.Date.AddDays(daysAhead).AddHours(hour);

    private static object Body(Guid courtId, DateTime start, int minutes = 60, Guid? teamId = null, string area = "Full") =>
        new { courtId, teamId, startLocal = start.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture), durationMinutes = minutes, notes = "n", area };

    private static Uri Path(string path) => new(path, UriKind.Relative);

    private async Task<T> InDbAsync<T>(Func<CourtsideDbContext, Task<T>> work)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<CourtsideDbContext>());
    }

    private async Task<(HttpClient Client, Guid Id)> NewPlayerAsync()
    {
        var email = $"booker-{Guid.NewGuid():N}@courtside.test";
        (await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register", new { fullName = "Booker", email, password = Password, acceptedPrivacyPolicy = true })).EnsureSuccessStatusCode();
        var id = await InDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        return (await StaffHelpers.LoginAsync(factory.CreateClient(), email, Password), id);
    }

    private Task<Guid> NewCourtAsync() => InDbAsync(async db =>
    {
        var now = DateTimeOffset.UtcNow;
        var court = new Court
        {
            Id = Guid.CreateVersion7(),
            Name = $"P-{Guid.NewGuid():N}"[..14],
            HourlyRate = 100m,
            PeakHourlyRate = 150m,
            AllowsHalfBooking = true,
            SortOrder = 800,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Courts.Add(court);
        await db.SaveChangesAsync();
        return court.Id;
    });

    private Task<Guid> NewTeamAsync(Guid coachId) => InDbAsync(async db =>
    {
        var team = new Team { Id = Guid.CreateVersion7(), Name = $"P {Guid.NewGuid():N}"[..20], CoachUserId = coachId, IsActive = true, CreatedAt = DateTimeOffset.UtcNow };
        db.Teams.Add(team);
        await db.SaveChangesAsync();
        return team.Id;
    });

    /// <summary>A stored booking, for states the API can't reach on demand.</summary>
    private Task<Guid> StoreAsync(
        Guid courtId, Guid userId, DateTimeOffset start, BookingStatus status = BookingStatus.Confirmed, Guid? teamId = null) => InDbAsync(async db =>
    {
        var now = DateTimeOffset.UtcNow;
        var booking = new Booking
        {
            Id = Guid.CreateVersion7(),
            CourtId = courtId,
            TeamId = teamId,
            BookedByUserId = userId,
            StartUtc = start,
            EndUtc = start.AddHours(1),
            Status = status,
            Price = 100m,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking.Id;
    });

    private Task<Booking> StoredAsync(Guid id) => InDbAsync(db => db.Bookings.AsNoTracking().SingleAsync(b => b.Id == id));

    private static async Task<BookingBody> BookAsync(HttpClient client, Guid courtId, DateTime start)
    {
        var response = await client.PostAsJsonAsync(Bookings, Body(courtId, start));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BookingBody>())!;
    }

    private static async Task<List<Guid>> ListAsync(HttpClient client, int daysAhead, string extra = "")
    {
        var from = DateTime.UtcNow.Date.AddDays(daysAhead).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        return [.. (await client.GetFromJsonAsync<List<BookingBody>>(Path($"{Bookings}?from={from}{extra}")))!.Select(b => b.Id)];
    }

    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task WithApprovalAsync(Func<Task> test)
    {
        Task<int> SetAsync(bool value) => InDbAsync(async db =>
        {
            (await db.HallSettings.SingleAsync()).RequiresApproval = value;
            return await db.SaveChangesAsync();
        });
        await SetAsync(true);
        try
        {
            await test();
        }
        finally
        {
            await SetAsync(false);
        }
    }

    [Fact]
    public async Task Player_Books_Sees_Moves_AndCancelsTheirOwnBooking()
    {
        var (player, _) = await NewPlayerAsync();
        var courtId = await NewCourtAsync();

        var created = await BookAsync(player, courtId, At(200, 16));
        var details = await player.GetFromJsonAsync<DetailsBody>(Path($"{Bookings}/{created.Id}"));
        var listed = await ListAsync(player, 200);
        var move = await player.PatchAsJsonAsync($"{Bookings}/{created.Id}", Body(courtId, At(201, 18)));
        var moved = await move.Content.ReadFromJsonAsync<BookingBody>();
        var cancel = await player.PostAsJsonAsync($"{Bookings}/{created.Id}/cancel", new { reason = "x" });
        var cancelled = await cancel.Content.ReadFromJsonAsync<BookingBody>();

        Assert.Equal(("Confirmed", 100m, true, null), (created.Status, created.Price, created.CanEdit, created.TeamId));
        Assert.Equal(created.Id, details!.Booking.Id);
        Assert.Equal([created.Id], listed);
        Assert.Equal(HttpStatusCode.OK, move.StatusCode);
        Assert.Equal((150m, At(201, 18)), (moved!.Price, moved.StartLocal));
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal(("Cancelled", false), (cancelled!.Status, cancelled.IsLateCancellation));
    }

    [Fact]
    public async Task Player_GetsTheSameRulesAsACoach()
    {
        var (player, playerId) = await NewPlayerAsync();
        var courtId = await NewCourtAsync();
        var soon = await StoreAsync(courtId, playerId, DateTimeOffset.UtcNow.AddHours(3));
        await BookAsync(player, courtId, At(202, 10));

        var late = await player.PostAsJsonAsync($"{Bookings}/{soon}/cancel", new { reason = "x" });
        var tooLate = await player.PatchAsJsonAsync($"{Bookings}/{await StoreAsync(courtId, playerId, DateTimeOffset.UtcNow.AddHours(5))}", Body(courtId, At(203, 10)));
        var closed = await player.PostAsJsonAsync(Bookings, Body(courtId, At(202, 5)));
        var taken = await ProblemAsync(await player.PostAsJsonAsync(Bookings, Body(courtId, At(202, 10))), HttpStatusCode.Conflict);

        Assert.True((await late.Content.ReadFromJsonAsync<BookingBody>())!.IsLateCancellation);
        Assert.Equal(HttpStatusCode.Conflict, tooLate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, closed.StatusCode);
        Assert.EndsWith("/booking-conflict", taken.GetProperty("type").GetString(), StringComparison.Ordinal);
        Assert.Equal(1, taken.GetProperty("conflicts").GetArrayLength());
        Assert.NotEqual(0, taken.GetProperty("alternatives").GetArrayLength());
    }

    [Fact]
    public async Task Approval_AppliesToAPlayer_AndWithdrawingARequestIsNeverLate()
    {
        var (player, playerId) = await NewPlayerAsync();
        var courtId = await NewCourtAsync();
        await WithApprovalAsync(async () =>
        {
            var preview = await (await player.PostAsJsonAsync(Preview, Body(courtId, At(204, 10)))).Content.ReadFromJsonAsync<PreviewBody>();
            Assert.Equal("Pending", preview!.InitialStatus);
            Assert.Equal("Pending", (await BookAsync(player, courtId, At(204, 10))).Status);
        });
        var pending = await StoreAsync(courtId, playerId, DateTimeOffset.UtcNow.AddHours(3), BookingStatus.Pending);

        var cancelled = await (await player.PostAsJsonAsync($"{Bookings}/{pending}/cancel", new { reason = "x" })).Content.ReadFromJsonAsync<BookingBody>();

        Assert.False(cancelled!.IsLateCancellation);
    }

    /// <summary>A coach who lost the role keeps appearing as their old team's coach. They, and a team's own player, book privately only.</summary>
    [Fact]
    public async Task Player_WhoStillAppearsAsACoach_HasOnlyTheirPrivateBookings()
    {
        var (player, playerId) = await NewPlayerAsync();
        var (other, otherId) = await NewPlayerAsync();
        var courtId = await NewCourtAsync();
        var teamId = await NewTeamAsync(playerId);
        var start = new DateTimeOffset(At(205, 8), TimeSpan.Zero);
        var mine = await StoreAsync(courtId, playerId, start);
        var hidden = new[]
        {
            await StoreAsync(courtId, playerId, start.AddHours(1), teamId: teamId), // made by them, for the team
            await StoreAsync(courtId, otherId, start.AddHours(2), teamId: teamId),
            await StoreAsync(courtId, otherId, start.AddHours(3)),
        };

        Assert.Equal([mine], await ListAsync(player, 205));
        Assert.Empty(await ListAsync(player, 205, $"&teamId={teamId}"));
        foreach (var id in hidden)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(Path($"{Bookings}/{id}"))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await player.PatchAsJsonAsync($"{Bookings}/{id}", Body(courtId, At(206, 10)))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await player.PostAsJsonAsync($"{Bookings}/{id}/cancel", new { reason = "x" })).StatusCode);
        }
        foreach (var (client, url) in new[] { (player, Bookings), (player, Preview), (other, Bookings), (other, Preview) })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(Body(courtId, At(206, 10), teamId: teamId)) };
            request.Headers.AcceptLanguage.ParseAdd("en");
            var problem = await ProblemAsync(await client.SendAsync(request), HttpStatusCode.BadRequest);
            Assert.Equal("Team not found or not yours.", problem.GetProperty("errors").GetProperty("teamId")[0].GetString());
        }
    }

    [Fact]
    public async Task SixthUpcomingBooking_Returns409_UntilOneIsCancelled()
    {
        var (player, playerId) = await NewPlayerAsync();
        var courtId = await NewCourtAsync();
        // None of these count: started, cancelled, for a team.
        await StoreAsync(courtId, playerId, DateTimeOffset.UtcNow.AddMinutes(-30));
        await StoreAsync(courtId, playerId, DateTimeOffset.UtcNow.AddDays(3), BookingStatus.Cancelled);
        await StoreAsync(courtId, playerId, DateTimeOffset.UtcNow.AddDays(4), teamId: await NewTeamAsync(playerId));
        await StoreAsync(courtId, playerId, DateTimeOffset.UtcNow.AddDays(5), BookingStatus.Pending); // counts
        BookingBody last = null!;
        for (var i = 0; i < 4; i++)
        {
            last = await BookAsync(player, courtId, At(210 + i, 10));
        }

        async Task<JsonElement> RefusedAsync(string language)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Bookings) { Content = JsonContent.Create(Body(courtId, At(215, 10))) };
            request.Headers.AcceptLanguage.ParseAdd(language);
            return await ProblemAsync(await player.SendAsync(request), HttpStatusCode.Conflict);
        }
        var english = await RefusedAsync("en");
        var hebrew = await RefusedAsync("he");
        var preview = await player.PostAsJsonAsync(Preview, Body(courtId, At(215, 10)));
        var move = await player.PatchAsJsonAsync($"{Bookings}/{last.Id}", Body(courtId, At(214, 12)));
        (await player.PostAsJsonAsync($"{Bookings}/{last.Id}/cancel", new { reason = "x" })).EnsureSuccessStatusCode();

        Assert.Equal("You already have 5 upcoming bookings. Cancel one, or wait until one has passed.", english.GetProperty("title").GetString());
        Assert.Contains("5 הזמנות", hebrew.GetProperty("title").GetString(), StringComparison.Ordinal);
        Assert.False(english.TryGetProperty("alternatives", out _));
        Assert.DoesNotContain("booking-conflict", english.GetRawText(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal(HttpStatusCode.OK, move.StatusCode);
        await BookAsync(player, courtId, At(215, 10));
    }

    [Fact]
    public async Task RequestsSentTogether_CannotPassTheLimit()
    {
        var (player, playerId) = await NewPlayerAsync();
        var courts = new[] { await NewCourtAsync(), await NewCourtAsync(), await NewCourtAsync() };

        var responses = await Task.WhenAll(Enumerable.Range(0, 15).Select(i =>
            player.PostAsJsonAsync(Bookings, Body(courts[i % 3], At(220 + i, 10)))));

        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(10, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(5, await InDbAsync(db => db.Bookings.CountAsync(b => b.BookedByUserId == playerId)));
    }

    /// <summary>Private and team bookings of one coach on one court: they take their locks in an order that can't deadlock.</summary>
    [Fact]
    public async Task Coach_HasNoLimit_AndMixedBookingsSentTogetherAllSucceed()
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        var coach = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        var coachId = await InDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        var (courtId, teamId) = (await NewCourtAsync(), await NewTeamAsync(coachId));

        var responses = await Task.WhenAll(Enumerable.Range(0, 16).Select(i =>
            coach.PostAsJsonAsync(Bookings, Body(courtId, At(240 + i, 10), teamId: i % 2 == 0 ? teamId : null))));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
    }

    [Theory]
    [InlineData("Player")]
    [InlineData("Coach")]
    [InlineData("Admin")]
    public async Task Preview_ReturnsThePrice_AndSavesNothing(string role)
    {
        var client = await factory.LoginAsAsync(role);
        var courtId = await NewCourtAsync();

        var response = await client.PostAsJsonAsync(Preview, Body(courtId, At(260, 16), 120, area: "HalfA"));
        var preview = await response.Content.ReadFromJsonAsync<PreviewBody>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((courtId, "HalfA", null, 120), (preview!.CourtId, preview.Area, preview.TeamId, preview.DurationMinutes));
        Assert.Equal((At(260, 16), At(260, 18)), (preview.StartLocal, preview.EndLocal));
        Assert.Equal((125m, "Confirmed", true), (preview.Price, preview.InitialStatus, preview.IsAvailable)); // (100 + 150) / 2
        Assert.Empty(preview.Alternatives);
        Assert.False(await InDbAsync(db => db.Bookings.AnyAsync(b => b.CourtId == courtId)));
    }

    [Fact]
    public async Task Preview_OfATakenSlot_Is200WithAlternatives_AndBadInputIs400()
    {
        var (player, playerId) = await NewPlayerAsync();
        var courtId = await NewCourtAsync();
        await BookAsync(player, courtId, At(261, 10));

        var taken = await (await player.PostAsJsonAsync(Preview, Body(courtId, At(261, 10)))).Content.ReadFromJsonAsync<PreviewBody>();
        var (off, noCourt, tooShort) = (Body(courtId, At(261, 10).AddMinutes(10)), Body(Guid.NewGuid(), At(261, 10)), Body(courtId, At(261, 10), 30));

        Assert.False(taken!.IsAvailable);
        Assert.NotEmpty(taken.Alternatives);
        foreach (var (body, key) in new[] { (off, "startLocal"), (noCourt, "courtId"), (tooShort, "durationMinutes") })
        {
            foreach (var url in new[] { Preview, Bookings })
            {
                var problem = await ProblemAsync(await player.PostAsJsonAsync(url, body), HttpStatusCode.BadRequest);
                Assert.True(problem.GetProperty("errors").TryGetProperty(key, out _), $"{url}: {key}");
            }
        }
        Assert.Equal(1, await InDbAsync(db => db.Bookings.CountAsync(b => b.BookedByUserId == playerId)));
    }

    [Fact]
    public async Task WithoutSigningIn_Everything_Returns401()
    {
        var anonymous = factory.CreateClient();
        var body = Body(Guid.NewGuid(), At(262, 10));

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(Bookings, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(Preview, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PatchAsJsonAsync($"{Bookings}/{Guid.NewGuid()}", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync($"{Bookings}/{Guid.NewGuid()}/cancel", new { reason = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Path(Bookings))).StatusCode);
    }

    [Fact]
    public async Task Player_StillGets403_ForSeriesApprovalAndPayments()
    {
        var (player, playerId) = await NewPlayerAsync();
        var id = await StoreAsync(await NewCourtAsync(), playerId, DateTimeOffset.UtcNow.AddDays(263), BookingStatus.Pending);

        foreach (var path in new[] { "series", $"{id}/approve", $"{id}/reject", $"{id}/payments" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsJsonAsync($"{Bookings}/{path}", new { })).StatusCode);
        }
    }

    [Fact]
    public async Task HomePage_ShowsAPlayerTheirOwnBookingsOfToday()
    {
        var (player, playerId) = await NewPlayerAsync();
        var (_, otherId) = await NewPlayerAsync();
        var hall = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");
        var noon = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, hall).Date.AddHours(12);
        var start = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(noon, hall), TimeSpan.Zero);
        var mine = await StoreAsync(await NewCourtAsync(), playerId, start);
        await StoreAsync(await NewCourtAsync(), otherId, start);

        var home = await player.GetFromJsonAsync<HomeBody>(Path("/api/v1/me/home"));

        Assert.Equal([mine], home!.TodayBookings.Select(b => b.Id));
    }

    [Fact]
    public async Task DeletingTheAccount_CancelsOnlyItsUpcomingPrivateBookings()
    {
        var (player, playerId) = await NewPlayerAsync();
        var (_, otherId) = await NewPlayerAsync();
        var courtId = await NewCourtAsync();
        var now = DateTimeOffset.UtcNow;
        var far = await StoreAsync(courtId, playerId, now.AddDays(10));
        var late = await StoreAsync(courtId, playerId, now.AddHours(3));
        var pending = await StoreAsync(courtId, playerId, now.AddHours(5), BookingStatus.Pending);
        var started = await StoreAsync(courtId, playerId, now.AddMinutes(-30));
        var team = await StoreAsync(courtId, playerId, now.AddDays(11), teamId: await NewTeamAsync(otherId));
        var others = await StoreAsync(courtId, otherId, now.AddDays(12));

        var wrong = await player.PostAsJsonAsync("/api/v1/me/delete", new { password = "not-my-password" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(BookingStatus.Confirmed, (await StoredAsync(far)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await player.PostAsJsonAsync("/api/v1/me/delete", new { password = Password })).StatusCode);

        foreach (var (id, isLate) in new[] { (far, false), (late, true), (pending, false) })
        {
            var booking = await StoredAsync(id);
            Assert.Equal((BookingStatus.Cancelled, isLate, playerId), (booking.Status, booking.IsLateCancellation, booking.BookedByUserId));
            Assert.NotNull(booking.CancelledAt);
        }
        foreach (var id in new[] { started, team, others })
        {
            Assert.Equal(BookingStatus.Confirmed, (await StoredAsync(id)).Status);
        }
    }

    [Fact]
    public async Task BookingWhileTheAccountIsDeleted_LeavesNoCourtHeld()
    {
        var (player, playerId) = await NewPlayerAsync();
        var courtId = await NewCourtAsync();

        var bookings = Enumerable.Range(0, 4).Select(i => player.PostAsJsonAsync(Bookings, Body(courtId, At(270 + i, 10)))).ToList();
        var delete = player.PostAsJsonAsync("/api/v1/me/delete", new { password = Password });
        bookings.AddRange(Enumerable.Range(4, 8).Select(i => player.PostAsJsonAsync(Bookings, Body(courtId, At(270 + i, 10)))));
        var responses = await Task.WhenAll(bookings);

        Assert.Equal(HttpStatusCode.NoContent, (await delete).StatusCode);
        Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Unauthorized, HttpStatusCode.Conflict }));
        Assert.False(await InDbAsync(db => db.Bookings.AnyAsync(b => b.BookedByUserId == playerId && b.Status != BookingStatus.Cancelled)));
    }

    /// <summary>A fraction of a second would pass as a whole hour and block the next slot.</summary>
    [Fact]
    public async Task AFractionOfASecond_Returns400_OnCreateAndMove()
    {
        var (player, playerId) = await NewPlayerAsync();
        var courtId = await NewCourtAsync();
        var booking = await BookAsync(player, courtId, At(290, 10));
        var body = new { courtId, startLocal = At(290, 12).ToString("s", CultureInfo.InvariantCulture) + ".0009", durationMinutes = 60, notes = "n" };

        foreach (var response in new[]
        {
            await player.PostAsJsonAsync(Bookings, body), await player.PostAsJsonAsync(Preview, body), await player.PatchAsJsonAsync($"{Bookings}/{booking.Id}", body),
        })
        {
            var problem = await ProblemAsync(response, HttpStatusCode.BadRequest);
            Assert.True(problem.GetProperty("errors").TryGetProperty("startLocal", out _));
        }
        Assert.Equal(1, await InDbAsync(db => db.Bookings.CountAsync(b => b.BookedByUserId == playerId)));
    }

    [Fact]
    public async Task FreeText_IsInTheExport_AndIsClearedFromPrivateBookingsOnDeletion()
    {
        var (player, playerId) = await NewPlayerAsync();
        var (_, otherId) = await NewPlayerAsync();
        var courtId = await NewCourtAsync();
        var now = DateTimeOffset.UtcNow;
        var past = await StoreAsync(courtId, playerId, now.AddDays(-20));
        var cancelled = await StoreAsync(courtId, playerId, now.AddDays(-10), BookingStatus.Cancelled);
        var upcoming = await StoreAsync(courtId, playerId, now.AddDays(10));
        var team = await StoreAsync(courtId, playerId, now.AddDays(11), teamId: await NewTeamAsync(otherId));
        var others = await StoreAsync(courtId, otherId, now.AddDays(12));
        await InDbAsync(db => db.Bookings.Where(b => b.CourtId == courtId)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Notes, "my note").SetProperty(b => b.CancellationReason, "my reason")));

        var export = (await player.GetFromJsonAsync<JsonElement>(Path("/api/v1/me/data"))).GetProperty("bookings").EnumerateArray().ToList();
        (await player.PostAsJsonAsync("/api/v1/me/delete", new { password = Password })).EnsureSuccessStatusCode();

        Assert.Equal(4, export.Count);
        Assert.All(export, b => Assert.Equal(("my note", "my reason"), (b.GetProperty("notes").GetString(), b.GetProperty("cancellationReason").GetString())));
        foreach (var (id, status) in new[] { (past, BookingStatus.Confirmed), (cancelled, BookingStatus.Cancelled), (upcoming, BookingStatus.Cancelled) })
        {
            var booking = await StoredAsync(id);
            Assert.Equal((status, null, null), (booking.Status, booking.Notes, booking.CancellationReason));
        }
        foreach (var id in new[] { team, others })
        {
            var booking = await StoredAsync(id);
            Assert.Equal(("my note", "my reason"), (booking.Notes, booking.CancellationReason));
        }
    }

    /// <summary>The account changes while the request is on its way: whatever commits first decides, and no booking is left behind.</summary>
    [Theory]
    [InlineData(true, HttpStatusCode.Unauthorized)]
    [InlineData(false, HttpStatusCode.Forbidden)]
    public async Task PrivateSeries_ChecksTheAccountAgain(bool deleted, HttpStatusCode expected)
    {
        var (email, password) = await factory.NewCoachCredentialsAsync();
        var coach = await StaffHelpers.LoginAsync(factory.CreateClient(), email, password);
        var courtId = await NewCourtAsync();
        var from = DateOnly.FromDateTime(At(292, 0));
        Task<HttpResponseMessage> request = null!;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CourtsideDbContext>();
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync();
                await db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Users" WHERE "Email" = {email} FOR UPDATE""");
                var user = await db.Users.SingleAsync(u => u.Email == email);
                (user.IsActive, user.Role) = (!deleted, deleted ? UserRole.Coach : UserRole.Player);
                await db.SaveChangesAsync();

                request = coach.PostAsJsonAsync($"{Bookings}/series",
                    new { courtId, dayOfWeek = from.DayOfWeek.ToString(), startTime = "10:00", durationMinutes = 60, fromDate = from, toDate = from.AddDays(14) });
                // Wait until the request is stuck on the account's row (or done, which fails the test below).
                while (!request.IsCompleted && await db.Database.SqlQuery<int>(
                    $"""SELECT count(*)::int AS "Value" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'""").SingleAsync() == 0)
                {
                    await Task.Delay(50);
                }
                await transaction.CommitAsync();
            });
        }

        Assert.Equal(expected, (await request).StatusCode);
        Assert.False(await InDbAsync(db => db.Bookings.AnyAsync(b => b.CourtId == courtId)));
        Assert.False(await InDbAsync(db => db.RecurringSeries.AnyAsync(s => s.CourtId == courtId)));
    }
}
