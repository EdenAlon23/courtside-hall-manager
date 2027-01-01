using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Courtside.Data.Repositories;

internal sealed class PlayerRepository(CourtsideDbContext db) : IPlayerRepository
{
    public Task<Player?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Players.Include(p => p.Memberships).ThenInclude(m => m.Team!.Coach).FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Player?> GetByUserIdAsync(Guid userId, CancellationToken ct) =>
        db.Players.Include(p => p.Memberships).ThenInclude(m => m.Team).ThenInclude(t => t!.Coach)
            .FirstOrDefaultAsync(p => p.UserId == userId, ct);

    public async Task<IReadOnlyDictionary<Guid, Player>> GetByUserIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, Player>();
        }

        var players = await db.Players.AsNoTracking().Include(p => p.Memberships).ThenInclude(m => m.Team)
            .Where(p => p.UserId != null && userIds.Contains(p.UserId!.Value))
            .AsSplitQuery()
            .ToListAsync(ct);
        return players.ToDictionary(p => p.UserId!.Value);
    }

    public async Task<IReadOnlyList<TeamMember>> GetRosterAsync(Guid teamId, CancellationToken ct) =>
        // Identity resolution permits the Player -> Memberships -> Team back-reference (a plain no-tracking query rejects the cycle).
        await db.TeamMembers.AsNoTrackingWithIdentityResolution()
            .Include(m => m.Player!).ThenInclude(p => p.Memberships).ThenInclude(o => o.Team!.Coach)
            .Where(m => m.TeamId == teamId)
            .OrderBy(m => m.JerseyNumber == null).ThenBy(m => m.JerseyNumber).ThenBy(m => m.Player!.FullName)
            .AsSplitQuery()
            .ToListAsync(ct);

    public Task<TeamMember?> GetMembershipAsync(Guid teamId, Guid playerId, CancellationToken ct) =>
        db.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == teamId && m.PlayerId == playerId, ct);

    public Task<bool> JerseyTakenAsync(Guid teamId, short jerseyNumber, Guid? excludePlayerId, CancellationToken ct) =>
        db.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.JerseyNumber == jerseyNumber && (excludePlayerId == null || m.PlayerId != excludePlayerId), ct);

    public void Add(Player player) => db.Players.Add(player);

    public void AddMembership(TeamMember membership) => db.TeamMembers.Add(membership);

    public void RemoveMembership(TeamMember membership) => db.TeamMembers.Remove(membership);

    public async Task RemoveWithHistoryAsync(Player player, CancellationToken ct)
    {
        // Delivery rows reference the player with Restrict (they are history), so they go first, in the same SaveChanges.
        db.MessageRecipients.RemoveRange(await db.MessageRecipients.Where(r => r.PlayerId == player.Id).ToListAsync(ct));
        db.Players.Remove(player);
    }

    public async Task<IReadOnlyList<Player>> SearchCandidatesAsync(string? nameSearch, string? accountPhoneE164, int take, CancellationToken ct)
    {
        var hasNameSearch = !string.IsNullOrWhiteSpace(nameSearch);
        if (!hasNameSearch && accountPhoneE164 is null)
        {
            // "Without it, only cards with a matching phone are returned": no phone on the account means no matches.
            return [];
        }

        var query = db.Players.AsNoTracking().Include(p => p.Memberships).ThenInclude(m => m.Team)
            .Where(p => p.UserId == null && p.Memberships.Count > 0);

        query = hasNameSearch
            ? query.Where(p => EF.Functions.ILike(p.FullName, $"%{EscapeLike(nameSearch!.Trim())}%", "\\"))
            : query.Where(p => p.PhoneE164 == accountPhoneE164);

        return await query
            .OrderByDescending(p => accountPhoneE164 != null && p.PhoneE164 == accountPhoneE164)
            .ThenBy(p => p.FullName)
            .Take(take)
            .AsSplitQuery()
            .ToListAsync(ct);
    }

    public async Task<bool> TryConnectUserAsync(Guid playerId, Guid userId, CancellationToken ct)
    {
        try
        {
            return await db.Players
                .Where(p => p.Id == playerId && p.UserId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.UserId, userId), ct) == 1;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Lost the race: another card was connected to this same account a moment ago (IX_Players_UserId).
            return false;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return false;
        }
    }

    public Task DisconnectByUserIdAsync(Guid userId, CancellationToken ct) =>
        db.Players.Where(p => p.UserId == userId).ExecuteUpdateAsync(s => s.SetProperty(p => p.UserId, (Guid?)null), ct);

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
}

internal sealed class TeamEventRepository(CourtsideDbContext db) : ITeamEventRepository
{
    public Task<TeamEvent?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.TeamEvents.Include(e => e.Team!.Coach).Include(e => e.Rsvps).FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<TeamEvent>> ListAsync(
        IReadOnlyCollection<Guid> teamIds, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct) =>
        await db.TeamEvents.AsNoTracking().Include(e => e.Team).Include(e => e.Rsvps)
            .Where(e => teamIds.Contains(e.TeamId) && e.StartUtc < toUtc && e.EndUtc > fromUtc)
            .OrderBy(e => e.StartUtc)
            .AsSplitQuery()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<TeamEvent>> ListByBookingAsync(Guid bookingId, CancellationToken ct) =>
        await db.TeamEvents.Where(e => e.BookingId == bookingId).ToListAsync(ct);

    // Lock first, read second: the read then sees everything the previous lock holder committed.
    public async Task<TeamEvent?> GetByIdForUpdateAsync(Guid id, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "TeamEvents" WHERE "Id" = {id} FOR UPDATE""", ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<IReadOnlyList<TeamEvent>> ListByBookingForUpdateAsync(Guid bookingId, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "TeamEvents" WHERE "BookingId" = {bookingId} ORDER BY "Id" FOR UPDATE""", ct);
        return await db.TeamEvents.Include(e => e.Rsvps).Where(e => e.BookingId == bookingId).ToListAsync(ct);
    }

    public Task<int> CountMissingAnswersAsync(Guid coachUserId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct) =>
        db.TeamEvents
            .Where(e => !e.IsCancelled && e.StartUtc > fromUtc && e.StartUtc < toUtc && e.Team!.IsActive && e.Team.CoachUserId == coachUserId)
            .SelectMany(e => db.TeamMembers.Where(m => m.TeamId == e.TeamId && !e.Rsvps.Any(r => r.PlayerId == m.PlayerId)))
            .CountAsync(ct);

    public async Task RemoveUpcomingAnswersAsync(Guid teamId, Guid playerId, DateTimeOffset afterUtc, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "TeamEvents" WHERE "TeamId" = {teamId} AND "StartUtc" > {afterUtc} ORDER BY "Id" FOR UPDATE""", ct);
        db.EventRsvps.RemoveRange(await db.EventRsvps
            .Where(r => r.PlayerId == playerId && db.TeamEvents.Any(e => e.Id == r.EventId && e.TeamId == teamId && e.StartUtc > afterUtc))
            .ToListAsync(ct));
    }

    public async Task<IReadOnlyList<TeamEvent>> ListStartedAsync(Guid teamId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct) =>
        await db.TeamEvents.AsNoTracking().Include(e => e.Rsvps)
            .Where(e => e.TeamId == teamId && !e.IsCancelled && e.StartUtc >= fromUtc && e.StartUtc < toUtc)
            .AsSplitQuery()
            .ToListAsync(ct);

    public void Add(TeamEvent teamEvent) => db.TeamEvents.Add(teamEvent);

    public void AddRsvp(EventRsvp rsvp) => db.EventRsvps.Add(rsvp);
}

internal sealed class MessageRepository(CourtsideDbContext db) : IMessageRepository
{
    public Task<Message?> GetByIdAsync(Guid id, bool demoRecipientsOnly, CancellationToken ct) =>
        db.Messages.AsNoTracking()
            .Include(m => m.Team!.Coach).Include(m => m.Sender)
            .Include(m => m.Recipients.Where(r => !demoRecipientsOnly || r.Player!.Memberships.Any(t => EF.Functions.Like(t.Team!.Coach!.Email, "%" + User.SharedDemoDomain))))
            .ThenInclude(r => r.Player)
            .AsSplitQuery()
            .FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<Message>> ListAsync(Guid? teamId, Guid? visibleToCoachId, bool demoOnly, int take, CancellationToken ct)
    {
        var query = db.Messages.AsNoTracking().Include(m => m.Team).Include(m => m.Sender).Include(m => m.Recipients).AsSplitQuery();
        if (teamId is { } id)
        {
            query = query.Where(m => m.TeamId == id);
        }
        if (visibleToCoachId is { } coachId)
        {
            query = query.Where(m => m.SenderUserId == coachId || (m.Team != null && m.Team.CoachUserId == coachId));
        }
        if (demoOnly)
        {
            query = query.Where(m => m.Sender!.Email.EndsWith(User.SharedDemoDomain)
                && (m.TeamId == null || m.Team!.Coach!.Email.EndsWith(User.SharedDemoDomain)));
        }
        return await query.OrderByDescending(m => m.CreatedAt).Take(take).ToListAsync(ct);
    }

    public Task<bool> RecentDuplicateExistsAsync(Guid senderUserId, Guid? teamId, string body, DateTimeOffset sinceUtc, CancellationToken ct) =>
        db.Messages.AnyAsync(m => m.SenderUserId == senderUserId && m.TeamId == teamId && m.Body == body && m.CreatedAt >= sinceUtc, ct);

    public async Task<IReadOnlyList<MessageRecipient>> GetInboxAsync(Guid playerId, int take, CancellationToken ct) =>
        await LatestInbox(playerId, take).AsNoTracking()
            .Include(r => r.Message!).ThenInclude(m => m.Sender)
            .Include(r => r.Message!).ThenInclude(m => m.Team)
            .ToListAsync(ct);

    public Task<int> CountUnreadInboxAsync(Guid playerId, int take, CancellationToken ct) =>
        LatestInbox(playerId, take).CountAsync(r => r.ReadAt == null, ct);

    private IQueryable<MessageRecipient> LatestInbox(Guid playerId, int take) =>
        db.MessageRecipients
            .Where(r => r.PlayerId == playerId && r.Channel == NotificationChannel.InApp && r.Status == DeliveryStatus.Delivered)
            .OrderByDescending(r => r.Message!.CreatedAt)
            .Take(take);

    public Task<MessageRecipient?> GetRecipientAsync(Guid recipientId, CancellationToken ct) =>
        db.MessageRecipients.FirstOrDefaultAsync(r => r.Id == recipientId, ct);

    public async Task<IReadOnlyList<MessageRecipient>> ClaimOutboxBatchAsync(DateTimeOffset now, TimeSpan lease, int batchSize, CancellationToken ct)
    {
        // One statement = atomic claim. SKIP LOCKED lets several workers run without blocking or double-sending.
        const string sql = """
            UPDATE "MessageRecipients"
               SET "Status" = @sending, "Attempts" = "Attempts" + 1, "NextAttemptAt" = @leaseUntil
             WHERE "Id" IN (
                   SELECT "Id" FROM "MessageRecipients"
                    WHERE "Status" IN (@queued, @sending) AND "NextAttemptAt" <= @now
                    ORDER BY "NextAttemptAt"
                    LIMIT @batch
                    FOR UPDATE SKIP LOCKED)
            RETURNING "Id";
            """;

        var ids = new List<Guid>();
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var openedHere = connection.State != System.Data.ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(ct);
        }
        try
        {
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("sending", (short)DeliveryStatus.Sending);
            command.Parameters.AddWithValue("queued", (short)DeliveryStatus.Queued);
            command.Parameters.AddWithValue("now", now);
            command.Parameters.AddWithValue("leaseUntil", now.Add(lease));
            command.Parameters.AddWithValue("batch", batchSize);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                ids.Add(reader.GetGuid(0));
            }
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }

        if (ids.Count == 0)
        {
            return [];
        }
        return await db.MessageRecipients.Include(r => r.Message).Where(r => ids.Contains(r.Id)).ToListAsync(ct);
    }

    public void Add(Message message) => db.Messages.Add(message);
}
