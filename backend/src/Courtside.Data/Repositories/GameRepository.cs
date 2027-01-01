using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Entities;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Courtside.Data.Repositories;

internal sealed class GameRepository(CourtsideDbContext db) : IGameRepository
{
    public async Task<IReadOnlyList<TeamGame>> ListByTeamAsync(Guid teamId, int take, CancellationToken ct) =>
        await db.TeamGames.AsNoTracking()
            .Include(g => g.Lines).ThenInclude(l => l.Player)
            .Where(g => g.TeamId == teamId)
            .OrderByDescending(g => g.PlayedOn).ThenByDescending(g => g.CreatedAt)
            .Take(take)
            .AsSplitQuery()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<TeamGame>> ListOnDayAsync(Guid teamId, DateOnly playedOn, CancellationToken ct) =>
        await db.TeamGames.AsNoTracking().Include(g => g.Lines).Where(g => g.TeamId == teamId && g.PlayedOn == playedOn).ToListAsync(ct);

    public Task<TeamGame?> GetAsync(Guid teamId, Guid gameId, CancellationToken ct) =>
        db.TeamGames.FirstOrDefaultAsync(g => g.Id == gameId && g.TeamId == teamId, ct);

    public async Task<IReadOnlyList<PlayerGameStat>> ListLinesAsync(IReadOnlyCollection<Guid> teamIds, CancellationToken ct) =>
        await db.PlayerGameStats.AsNoTracking()
            .Include(l => l.Game)
            .Where(l => teamIds.Contains(l.Game!.TeamId))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<TeamMember>> ListMembersAsync(IReadOnlyCollection<Guid> teamIds, CancellationToken ct) =>
        await db.TeamMembers.AsNoTracking()
            .Include(m => m.Player)
            .Where(m => teamIds.Contains(m.TeamId))
            .ToListAsync(ct);

    public void Add(TeamGame game) => db.TeamGames.Add(game);

    public void Remove(TeamGame game) => db.TeamGames.Remove(game);
}
