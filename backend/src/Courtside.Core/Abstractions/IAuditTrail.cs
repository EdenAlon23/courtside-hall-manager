namespace Courtside.Core.Abstractions;

/// <summary>
/// Records who did what to personal data (Privacy Protection (Data Security) Regulations 2017, regulation 10).
/// <see cref="Record"/> adds the row to the current unit of work, so it commits (or rolls back) with the change itself.
/// <see cref="RecordNowAsync"/> commits at once, for reads and failures that save nothing else.
/// </summary>
public interface IAuditTrail
{
    void Record(string action, string entityType, string? entityId, object? details = null, Guid? userId = null);

    Task RecordNowAsync(string action, string entityType, string? entityId, CancellationToken ct, object? details = null, Guid? userId = null);
}

/// <summary>The current request's actor and address, filled by the API layer (empty in background jobs).</summary>
public interface IRequestContext
{
    Guid? UserId { get; }
    string? IpAddress { get; }
}

/// <summary>Stable action names, so the log can be filtered and reported on.</summary>
public static class AuditActions
{
    public const string Register = "auth.register";
    public const string LoginSucceeded = "auth.login.succeeded";
    public const string LoginFailed = "auth.login.failed";
    public const string AccountLocked = "auth.account.locked";
    public const string PasswordChanged = "auth.password.changed";
    public const string ProfileUpdated = "user.profile.updated";
    public const string RoleChanged = "user.role.changed";
    public const string StatusChanged = "user.status.changed";
    public const string PlayerConnected = "user.player.connected";
    public const string PlayerDisconnected = "user.player.disconnected";
    public const string DataExported = "privacy.data.exported";
    public const string AccountDeleted = "privacy.account.deleted";
    public const string RosterViewed = "roster.viewed";
    public const string PlayerAdded = "player.added";
    public const string PlayerUpdated = "player.updated";
    public const string PlayerRemoved = "player.removed";
    public const string PlayerDeleted = "player.deleted";
    public const string RosterImported = "roster.imported";
    public const string MessageSent = "message.sent";
    public const string AuditViewed = "audit.viewed";
    public const string RetentionPurged = "retention.purged";
}
