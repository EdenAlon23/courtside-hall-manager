using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Entities;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Courtside.Data.Repositories;

internal sealed class AiUsageRepository(CourtsideDbContext db) : IAiUsageRepository
{
    public Task<int> CountSinceAsync(Guid userId, DateTimeOffset sinceUtc, CancellationToken ct) =>
        db.AiUsageLogs.CountAsync(l => l.UserId == userId && l.CreatedAt >= sinceUtc, ct);

    public void Add(AiUsageLog log) => db.AiUsageLogs.Add(log);
}
