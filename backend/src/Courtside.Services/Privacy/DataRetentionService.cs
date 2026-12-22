using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;

namespace Courtside.Services.Privacy;

/// <summary>Deletes personal data once its retention period (design spec 03, section 3.4) has passed.</summary>
public interface IDataRetentionService
{
    Task<RetentionResult> PurgeExpiredAsync(CancellationToken ct);
}

internal sealed class DataRetentionService(IPrivacyRepository privacy, IAuditTrail audit, IClock clock) : IDataRetentionService
{
    /// <summary>Expired refresh tokens (and the IP address stored with them) are kept this long for reuse detection, then deleted.</summary>
    public static readonly TimeSpan ExpiredTokens = TimeSpan.FromDays(30);

    /// <summary>Message content and delivery rows (phone numbers at send time).</summary>
    public static readonly TimeSpan Messages = TimeSpan.FromDays(365);

    /// <summary>AI usage rows only drive the daily quota; 90 days is enough for cost reviews.</summary>
    public static readonly TimeSpan AiUsage = TimeSpan.FromDays(90);

    /// <summary>Player cards on no team and with no account (left over from before removal deleted them).</summary>
    public static readonly TimeSpan OrphanPlayers = TimeSpan.FromDays(30);

    /// <summary>Audit trail rows (design spec 03, section 3.4).</summary>
    public static readonly TimeSpan AuditLogs = TimeSpan.FromDays(365);

    public async Task<RetentionResult> PurgeExpiredAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var result = await privacy.PurgeAsync(now - ExpiredTokens, now - Messages, now - AiUsage, now - OrphanPlayers, now - AuditLogs, ct);
        if (result != new RetentionResult(0, 0, 0, 0, 0))
        {
            await audit.RecordNowAsync(AuditActions.RetentionPurged, "Retention", null, ct, result);
        }
        return result;
    }
}
