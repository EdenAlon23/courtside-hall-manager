using System.Text.Json;

using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Entities;

namespace Courtside.Services.Audit;

internal sealed class AuditTrail(IAuditRepository audit, IUnitOfWork unitOfWork, IRequestContext request, IClock clock) : IAuditTrail
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Record(string action, string entityType, string? entityId, object? details = null, Guid? userId = null) =>
        audit.Add(new AuditLog
        {
            UserId = userId ?? request.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            OccurredAt = clock.UtcNow,
            IpAddress = request.IpAddress,
            DetailsJson = details is null ? null : JsonSerializer.Serialize(details, Json),
        });

    public async Task RecordNowAsync(string action, string entityType, string? entityId, CancellationToken ct, object? details = null, Guid? userId = null)
    {
        Record(action, entityType, entityId, details, userId);
        await unitOfWork.SaveChangesAsync(ct);
    }
}

/// <summary>Used outside an HTTP request (background jobs): no actor, no address.</summary>
public sealed class NoRequestContext : IRequestContext
{
    public Guid? UserId => null;
    public string? IpAddress => null;
}
