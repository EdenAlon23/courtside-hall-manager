using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Exceptions;

namespace Courtside.Services.Teams;

public sealed record TeamImageFile(byte[] Content, string ContentType, DateTimeOffset UpdatedAt);

public interface ITeamImageService
{
    /// <summary>Same visibility as the team itself: admin, the team's coach, or a rostered player.</summary>
    Task<TeamImageFile> GetAsync(CurrentUser user, Guid teamId, CancellationToken ct);

    /// <summary>Admin or the team's coach. Accepts PNG, JPEG or WebP up to 1 MB, recognized by the file's own bytes.</summary>
    Task<DateTimeOffset> SetAsync(CurrentUser user, Guid teamId, byte[] content, CancellationToken ct);

    Task DeleteAsync(CurrentUser user, Guid teamId, CancellationToken ct);
}

internal sealed class TeamImageService(ITeamRepository teams, ITeamService teamService, IUnitOfWork unitOfWork, IClock clock) : ITeamImageService
{
    public async Task<TeamImageFile> GetAsync(CurrentUser user, Guid teamId, CancellationToken ct)
    {
        await teamService.GetAsync(user, teamId, ct); // 404 when the caller cannot see this team
        var image = await teams.GetImageAsync(teamId, ct) ?? throw new NotFoundException(nameof(TeamImage), teamId);
        return new TeamImageFile(image.Content, image.ContentType, image.UpdatedAt);
    }

    public async Task<DateTimeOffset> SetAsync(CurrentUser user, Guid teamId, byte[] content, CancellationToken ct)
    {
        var team = await GetManagedTeamAsync(user, teamId, ct);
        var contentType = DetectContentType(content) ?? throw Invalid("The file must be a PNG, JPEG or WebP image.");
        if (content.Length > TeamImage.MaxBytes)
        {
            throw Invalid("The image must be 1 MB or smaller.");
        }

        // Postgres stores microseconds; round now so the version we return equals the one read back later.
        var utcNow = clock.UtcNow;
        var now = utcNow.AddTicks(-(utcNow.Ticks % 10));
        var image = await teams.GetImageAsync(teamId, ct);
        if (image is null)
        {
            teams.AddImage(new TeamImage { TeamId = teamId, Content = content, ContentType = contentType, UpdatedAt = now });
        }
        else
        {
            image.Content = content;
            image.ContentType = contentType;
            image.UpdatedAt = now;
        }
        team.ImageUpdatedAt = now;
        await unitOfWork.SaveChangesAsync(ct);
        return now;
    }

    public async Task DeleteAsync(CurrentUser user, Guid teamId, CancellationToken ct)
    {
        var team = await GetManagedTeamAsync(user, teamId, ct);
        if (await teams.GetImageAsync(teamId, ct) is { } image)
        {
            teams.RemoveImage(image);
        }
        team.ImageUpdatedAt = null;
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Magic-byte sniffing: the upload's Content-Type header and file name are client-controlled, the bytes are what a
    /// browser will actually decode. Anything else (SVG with script, HTML, executables) is rejected.
    /// </summary>
    internal static string? DetectContentType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return "image/png";
        }
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return "image/jpeg";
        }
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
        {
            return "image/webp";
        }
        return null;
    }

    private async Task<Team> GetManagedTeamAsync(CurrentUser user, Guid teamId, CancellationToken ct)
    {
        var team = await teams.GetByIdAsync(teamId, ct);
        return team is not null && user.CanManage(team) ? team : throw new NotFoundException(nameof(Team), teamId);
    }

    private static RequestValidationException Invalid(string message) =>
        new(new Dictionary<string, string[]> { ["file"] = [message] });
}
