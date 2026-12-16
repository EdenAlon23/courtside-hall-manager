namespace Courtside.Core.Entities;

/// <summary>
/// A team's picture (logo or group photo), kept in its own table so listing teams never loads the bytes.
/// One row per team; replacing the image overwrites it.
/// </summary>
public sealed class TeamImage
{
    public const int MaxBytes = 1024 * 1024;

    public Guid TeamId { get; set; }
    public required byte[] Content { get; set; }

    /// <summary>Detected from the file's own bytes (image/png, image/jpeg or image/webp), never from the upload header.</summary>
    public required string ContentType { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
