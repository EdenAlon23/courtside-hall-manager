using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Courtside.Data.Repositories;

internal sealed class AuditRepository(CourtsideDbContext db) : IAuditRepository
{
    public void Add(AuditLog entry) => db.AuditLogs.Add(entry);

    public async Task<(IReadOnlyList<AuditEntryDto> Items, int Total)> SearchAsync(AuditQuery query, CancellationToken ct)
    {
        var rows = db.AuditLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            // Prefix match: "player" finds player.added, player.deleted, ...
            rows = rows.Where(a => a.Action.StartsWith(query.Action));
        }
        if (query.UserId is { } userId)
        {
            rows = rows.Where(a => a.UserId == userId);
        }
        if (query.FromUtc is { } from)
        {
            rows = rows.Where(a => a.OccurredAt >= from);
        }
        if (query.ToUtc is { } to)
        {
            rows = rows.Where(a => a.OccurredAt < to);
        }

        var total = await rows.CountAsync(ct);
        var items = await rows
            .OrderByDescending(a => a.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(a => new AuditEntryDto(
                a.Id, a.OccurredAt, a.UserId,
                db.Users.Where(u => u.Id == a.UserId).Select(u => u.FullName).FirstOrDefault(),
                a.Action, a.EntityType, a.EntityId, a.IpAddress, a.DetailsJson))
            .ToListAsync(ct);
        return (items, total);
    }
}
