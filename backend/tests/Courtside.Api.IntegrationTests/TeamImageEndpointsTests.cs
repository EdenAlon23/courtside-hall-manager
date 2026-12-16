using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Courtside.Api.IntegrationTests;

[Collection(nameof(ApiTestGroup))]
public sealed class TeamImageEndpointsTests(CourtsideApiFactory factory)
{
    // Smallest valid PNG header bytes are enough: the server sniffs the signature, it does not decode the image.
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];
    private static readonly byte[] Webp = [.. "RIFF"u8, 0x24, 0, 0, 0, .. "WEBPVP8 "u8];

    private sealed record TeamBody(Guid Id, DateTimeOffset? ImageUpdatedAt);

    private sealed record ImageBody(DateTimeOffset ImageUpdatedAt);

    [Fact]
    public async Task Coach_UploadsReplacesAndDeletes_TheirTeamImage()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);

        var upload = await coach.PutAsync(new Uri($"/api/v1/teams/{team.Id}/image", UriKind.Relative), FileContent(Png, "logo.png", "image/png"));
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var version = (await upload.Content.ReadFromJsonAsync<ImageBody>())!.ImageUpdatedAt;

        var details = await coach.GetFromJsonAsync<TeamBody>(new Uri($"/api/v1/teams/{team.Id}", UriKind.Relative));
        Assert.Equal(version, details!.ImageUpdatedAt);

        var get = await coach.GetAsync(new Uri($"/api/v1/teams/{team.Id}/image", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal("image/png", get.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Png, await get.Content.ReadAsByteArrayAsync());

        // Replace with WebP, sent with a misleading header: the stored type comes from the bytes.
        await coach.PutAsync(new Uri($"/api/v1/teams/{team.Id}/image", UriKind.Relative), FileContent(Webp, "x.png", "image/png"));
        var replaced = await coach.GetAsync(new Uri($"/api/v1/teams/{team.Id}/image", UriKind.Relative));
        Assert.Equal("image/webp", replaced.Content.Headers.ContentType?.MediaType);

        Assert.Equal(HttpStatusCode.NoContent, (await coach.DeleteAsync(new Uri($"/api/v1/teams/{team.Id}/image", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await coach.GetAsync(new Uri($"/api/v1/teams/{team.Id}/image", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Upload_RejectsNonImagesAndOversizedFiles()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        var uri = new Uri($"/api/v1/teams/{team.Id}/image", UriKind.Relative);

        var svg = await coach.PutAsync(uri, FileContent("<svg onload=alert(1)>"u8.ToArray(), "logo.svg", "image/svg+xml"));
        var html = await coach.PutAsync(uri, FileContent("<html><script>x</script>"u8.ToArray(), "logo.png", "image/png"));
        var huge = await coach.PutAsync(uri, FileContent([.. Png, .. new byte[1024 * 1024]], "big.png", "image/png"));

        Assert.Equal(HttpStatusCode.BadRequest, svg.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, html.StatusCode);
        Assert.True(huge.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge, huge.StatusCode.ToString());
    }

    [Fact]
    public async Task OtherCoach_CannotSeeOrChange_TheImage()
    {
        var coach = await factory.LoginAsAsync("Coach");
        var team = await CreateTeamAsync(coach);
        await coach.PutAsync(new Uri($"/api/v1/teams/{team.Id}/image", UriKind.Relative), FileContent(Png, "logo.png", "image/png"));
        var other = await factory.NewCoachAsync();

        var get = await other.GetAsync(new Uri($"/api/v1/teams/{team.Id}/image", UriKind.Relative));
        var put = await other.PutAsync(new Uri($"/api/v1/teams/{team.Id}/image", UriKind.Relative), FileContent(Png, "logo.png", "image/png"));
        var anonymous = await factory.CreateClient().GetAsync(new Uri($"/api/v1/teams/{team.Id}/image", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    private static MultipartFormDataContent FileContent(byte[] bytes, string fileName, string contentType)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    private static async Task<TeamBody> CreateTeamAsync(HttpClient coach)
    {
        var response = await coach.PostAsJsonAsync("/api/v1/teams",
            new { name = $"תמונה {Guid.NewGuid():N}"[..20], ageGroup = "U14", color = "#22C55E", isActive = true });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TeamBody>())!;
    }
}
