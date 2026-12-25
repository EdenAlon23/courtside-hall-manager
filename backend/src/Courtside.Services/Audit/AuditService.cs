using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Services.Validation;

namespace Courtside.Services.Audit;

/// <summary>The hall admin's read view of the audit trail. Reading it is itself audited.</summary>
public interface IAuditService
{
    Task<PagedResult<AuditEntryDto>> SearchAsync(string? action, Guid? userId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int page, int pageSize, CancellationToken ct);
}

internal sealed class AuditService(IAuditRepository audit, IAuditTrail trail) : IAuditService
{
    public const int MaxPageSize = 100;

    public async Task<PagedResult<AuditEntryDto>> SearchAsync(
        string? action, Guid? userId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int page, int pageSize, CancellationToken ct)
    {
        (page, pageSize) = Paging.Clamp(page, pageSize, MaxPageSize);
        var (items, total) = await audit.SearchAsync(new AuditQuery(action?.Trim(), userId, fromUtc?.ToUniversalTime(), toUtc?.ToUniversalTime(), page, pageSize), ct);
        await trail.RecordNowAsync(AuditActions.AuditViewed, "AuditLog", null, ct, new { action, userId, page });
        return new PagedResult<AuditEntryDto>(items, page, pageSize, total);
    }
}
