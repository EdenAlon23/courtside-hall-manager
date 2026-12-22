namespace Courtside.Core.Entities;

/// <summary>
/// One security-relevant action on personal data (who, what, when, from where). Append-only: a database trigger rejects
/// UPDATE, and DELETE of rows younger than the 12-month retention period. Holds ids, never names or phone numbers,
/// and has no foreign keys, so it outlives the rows it describes.
/// </summary>
public sealed class AuditLog
{
    public const int MaxActionLength = 60;

    public long Id { get; set; }

    /// <summary>The acting user; null for anonymous requests (a failed login) and background jobs.</summary>
    public Guid? UserId { get; set; }

    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public string? EntityId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string? IpAddress { get; set; }

    /// <summary>Small JSON object with extra facts (counts, the new role). jsonb in Postgres.</summary>
    public string? DetailsJson { get; set; }
}
