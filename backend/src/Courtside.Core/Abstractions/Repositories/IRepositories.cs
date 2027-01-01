using Courtside.Core.Dtos;
using Courtside.Core.Entities;

namespace Courtside.Core.Abstractions.Repositories;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Same as <see cref="GetByIdAsync"/>, but locks the row (SELECT ... FOR UPDATE) until the ambient transaction
    /// commits or rolls back. Callers must only use this inside <see cref="IUnitOfWork.ExecuteSeriallyAsync"/>, so a
    /// concurrent change to the same user (a role change racing a card connect, for example) waits for this one to
    /// finish and then sees its committed result, instead of acting on a stale read.
    /// </summary>
    Task<User?> GetByIdForUpdateAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Makes this person's private bookings queue up until the ambient transaction ends, and returns the account as it is
    /// now (null when it is gone). Waits for an account deletion and the other way round, but not for rows that only
    /// refer to the user, so a booking write that already holds a court can't deadlock with it. Only inside
    /// <see cref="IUnitOfWork.ExecuteSeriallyAsync"/>, and before any court lock: user first, then courts.
    /// </summary>
    Task<(bool IsActive, Enums.UserRole Role)?> LockBookerAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Queues every change that can remove a hall admin (role, status, account deletion) behind one lock until the
    /// ambient transaction ends, so two of them at once can't leave the hall without an admin. Call it first, inside
    /// <see cref="IUnitOfWork.ExecuteSeriallyAsync"/>.
    /// </summary>
    Task LockAdminChangesAsync(CancellationToken ct);

    /// <summary>Is there another active admin who can really run the hall? The shared demo admin is read-only, so it doesn't count.</summary>
    Task<bool> AnyOtherHallAdminAsync(Guid userId, CancellationToken ct);

    Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct);
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct);
    Task<(IReadOnlyList<User> Items, int Total)> SearchAsync(string? search, int page, int pageSize, CancellationToken ct);

    /// <summary>Active users who can coach a team (Coach or Admin); <paramref name="demoOnly"/> leaves only the public demo accounts.</summary>
    Task<IReadOnlyList<User>> ListStaffAsync(bool demoOnly, CancellationToken ct);

    /// <summary>Read-only role and active flag, checked on every authenticated request (null when the user is gone).</summary>
    Task<(bool IsActive, Enums.UserRole Role)?> GetAuthStateAsync(Guid id, CancellationToken ct);

    void Add(User user);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct);
    Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct);

    /// <summary>
    /// Atomically marks the token as rotated into <paramref name="replacementId"/>, but only if no other request
    /// revoked it first (UPDATE ... WHERE RevokedAt IS NULL). Returns false when it lost the race.
    /// </summary>
    Task<bool> TryRotateAsync(Guid tokenId, Guid replacementId, DateTimeOffset now, CancellationToken ct);

    /// <summary>Fresh read (no tracking) of whether a token was rotated (has a replacement) or plainly revoked.</summary>
    Task<bool> WasRotatedAsync(Guid tokenId, CancellationToken ct);
    void Add(RefreshToken token);
}

public interface ICourtRepository
{
    Task<IReadOnlyList<Court>> ListAsync(bool includeInactive, CancellationToken ct);
    Task<Court?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken ct);
    void Add(Court court);
    void Remove(Court court);
}

public interface IHallSettingsRepository
{
    Task<HallSettings> GetAsync(CancellationToken ct);
}

/// <summary>Commits all tracked changes from the repositories in one transaction.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>
    /// Runs <paramref name="operation"/> and the changes it queues (entity edits, <c>Add</c>s, and audit entries)
    /// as one retried transaction, the same pattern used internally for serialized booking writes. Because the
    /// retrying execution strategy can run <paramref name="operation"/> again from scratch after a transient
    /// failure, it must only read/lock rows and queue changes on tracked entities/repositories; it must have no
    /// effect outside the database (no emails, no return value capture that assumes a single run).
    /// </summary>
    Task ExecuteSeriallyAsync(Func<CancellationToken, Task> operation, CancellationToken ct);
}

/// <param name="VisibleToUserId">Null for every booking; otherwise only what this person may see (BR-05).</param>
/// <param name="IncludeCoachedTeams">
/// Also the bookings of teams that name this person as their coach. False for a player: a team keeps naming its coach
/// after an admin takes the coach role away.
/// </param>
public sealed record BookingQuery(
    DateTimeOffset FromUtc, DateTimeOffset ToUtc, Guid? CourtId, Guid? TeamId, Guid? VisibleToUserId, bool IncludeCoachedTeams);

public interface IBookingRepository
{
    /// <summary>Loads a booking with court, team, booker and payments, tracked for updates.</summary>
    Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<Booking>> ListAsync(BookingQuery query, CancellationToken ct);

    /// <summary>
    /// How many active (Pending/Confirmed) bookings start after <c>FromUtc</c> and before <c>ToUtc</c>, with the same
    /// filters and visibility as <see cref="ListAsync"/>.
    /// </summary>
    Task<int> CountActiveStartingAsync(BookingQuery query, CancellationToken ct);

    /// <summary>Active (Pending/Confirmed) bookings without a team that this person made and that have not started.</summary>
    Task<int> CountUpcomingPrivateAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken ct);

    /// <summary>
    /// The bookings of <see cref="CountUpcomingPrivateAsync"/>, tracked and with their rows locked until the ambient
    /// transaction ends. Only inside <see cref="IUnitOfWork.ExecuteSeriallyAsync"/>.
    /// </summary>
    Task<IReadOnlyList<Booking>> ListUpcomingPrivateForUpdateAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken ct);

    /// <summary>Requests still waiting for the hall manager: Pending bookings that have not started.</summary>
    Task<int> CountPendingAsync(DateTimeOffset nowUtc, CancellationToken ct);

    /// <summary>Active (non-cancelled) bookings that overlap [fromUtc, toUtc) on the given courts. Optionally ignores one booking (when moving it).</summary>
    Task<IReadOnlyList<BusyRangeDto>> GetBusyRangesAsync(IReadOnlyCollection<Guid> courtIds, DateTimeOffset fromUtc, DateTimeOffset toUtc, Guid? excludeBookingId, CancellationToken ct);

    Task<IReadOnlyList<Booking>> ListWithOutstandingBalanceAsync(CancellationToken ct);

    /// <summary>
    /// Confirmed/Completed bookings on the given courts that overlap [fromUtc, toUtc), for the utilization report.
    /// Pending bookings may still be rejected and cancelled ones left the court free, so neither counts.
    /// </summary>
    Task<IReadOnlyList<BusyRangeDto>> ListForUtilizationAsync(IReadOnlyCollection<Guid> courtIds, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct);

    Task<bool> AnyForCourtAsync(Guid courtId, CancellationToken ct);

    /// <summary>Active half-court bookings on the court that have not ended yet.</summary>
    Task<bool> AnyUpcomingHalfBookingsAsync(Guid courtId, DateTimeOffset nowUtc, CancellationToken ct);

    /// <summary>
    /// Queues this transaction behind every other booking write on these courts (the lock a normal save takes too), so
    /// what it reads next stays true until it commits. Only inside <see cref="IUnitOfWork.ExecuteSeriallyAsync"/>, and
    /// always before any <see cref="ITeamEventRepository"/> lock: courts first, then events, so nothing can deadlock.
    /// </summary>
    Task LockCourtsAsync(IReadOnlyCollection<Guid> courtIds, CancellationToken ct);

    void Add(Booking booking);
    void AddSeries(RecurringSeries series);
    void AddPayment(Payment payment);
}

public interface ITeamRepository
{
    Task<Team?> GetByIdAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Locks the team row until the ambient transaction ends, so roster additions to one team queue up and each sees
    /// the players the previous one saved. Only inside <see cref="IUnitOfWork.ExecuteSeriallyAsync"/>.
    /// </summary>
    Task LockAsync(Guid id, CancellationToken ct);

    /// <summary>Whether an active team would be left without a coach if this account stopped coaching.</summary>
    Task<bool> AnyActiveForCoachAsync(Guid coachUserId, CancellationToken ct);

    /// <summary>Active teams with their coach; <paramref name="demoOnly"/> leaves only those a demo account coaches.</summary>
    Task<IReadOnlyList<Team>> ListActiveAsync(Guid? coachUserId, bool demoOnly, CancellationToken ct);
    Task<int> CountActiveForCoachAsync(Guid coachUserId, CancellationToken ct);

    /// <summary>Teams with their coach. Filters combine: coach's teams, teams where the user is a rostered player, or teams a demo account coaches.</summary>
    Task<IReadOnlyList<Team>> ListAsync(bool includeInactive, Guid? coachUserId, Guid? memberUserId, bool demoOnly, CancellationToken ct);

    Task<Dictionary<Guid, int>> CountMembersAsync(IReadOnlyCollection<Guid> teamIds, CancellationToken ct);
    Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken ct);
    void Add(Team team);

    Task<TeamImage?> GetImageAsync(Guid teamId, CancellationToken ct);
    void AddImage(TeamImage image);
    void RemoveImage(TeamImage image);
}

public interface IPlayerRepository
{
    /// <summary>Player with memberships and their teams, tracked.</summary>
    Task<Player?> GetByIdAsync(Guid id, CancellationToken ct);

    Task<Player?> GetByUserIdAsync(Guid userId, CancellationToken ct);

    /// <summary>The connected player (with teams) for each of the given users, keyed by user id. One query, not one per row.</summary>
    Task<IReadOnlyDictionary<Guid, Player>> GetByUserIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct);

    /// <summary>Roster rows with the player and the player's other memberships (for "also plays in").</summary>
    Task<IReadOnlyList<TeamMember>> GetRosterAsync(Guid teamId, CancellationToken ct);

    Task<TeamMember?> GetMembershipAsync(Guid teamId, Guid playerId, CancellationToken ct);
    Task<bool> JerseyTakenAsync(Guid teamId, short jerseyNumber, Guid? excludePlayerId, CancellationToken ct);
    void Add(Player player);
    void AddMembership(TeamMember membership);
    void RemoveMembership(TeamMember membership);

    /// <summary>
    /// Marks the player for hard deletion together with their delivery rows (which hold the phone number at send time).
    /// Memberships, RSVPs and stat lines cascade in the database. Committed by the unit of work.
    /// </summary>
    Task RemoveWithHistoryAsync(Player player, CancellationToken ct);

    /// <summary>
    /// Cards free to connect (user administration, A4): not connected to any account, and on at least one team.
    /// <paramref name="nameSearch"/> matches the name; without it, only cards whose phone equals
    /// <paramref name="accountPhoneE164"/> are returned. Cards with a matching phone come first, then by name.
    /// </summary>
    Task<IReadOnlyList<Player>> SearchCandidatesAsync(string? nameSearch, string? accountPhoneE164, int take, CancellationToken ct);

    /// <summary>
    /// Atomically connects the player to the user, but only if the player is not already connected to anyone.
    /// Returns false when it lost the race (to another connect of the same card, or of another card to the same
    /// account, caught here as the unique-index violation it causes).
    /// </summary>
    Task<bool> TryConnectUserAsync(Guid playerId, Guid userId, CancellationToken ct);

    /// <summary>Disconnects whichever card is connected to the user, if any. A no-op when none is.</summary>
    Task DisconnectByUserIdAsync(Guid userId, CancellationToken ct);
}

/// <summary>Queries behind the privacy features: the personal-data export, account deletion checks and retention purges.</summary>
public interface IPrivacyRepository
{
    /// <summary>For a demo account, without what it wrote to or about a team that isn't a demo team. The player card is not masked here.</summary>
    Task<MyDataExportDto> BuildExportAsync(User user, DateTimeOffset generatedAt, CancellationToken ct);

    /// <summary>Deletes the user's refresh tokens (with their IP addresses) and AI usage rows. Runs immediately.</summary>
    Task DeleteUserTracesAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Clears the free text (notes, cancellation reason) of every booking without a team this person made, past ones too.
    /// Runs immediately, so call it before loading any of those bookings for a change.
    /// </summary>
    Task ClearPrivateBookingTextAsync(Guid userId, DateTimeOffset now, CancellationToken ct);

    /// <summary>Deletes rows past their retention period. Each statement runs immediately (not through the unit of work).</summary>
    Task<RetentionResult> PurgeAsync(
        DateTimeOffset tokensExpiredBefore, DateTimeOffset messagesBefore, DateTimeOffset aiLogsBefore, DateTimeOffset orphansUntouchedSince,
        DateTimeOffset auditBefore, CancellationToken ct);
}

public interface IAuditRepository
{
    /// <summary>Tracked insert, committed by the unit of work.</summary>
    void Add(AuditLog entry);

    Task<(IReadOnlyList<AuditEntryDto> Items, int Total)> SearchAsync(AuditQuery query, CancellationToken ct);
}

public interface ITeamEventRepository
{
    Task<TeamEvent?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<TeamEvent>> ListAsync(IReadOnlyCollection<Guid> teamIds, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct);
    Task<IReadOnlyList<TeamEvent>> ListByBookingAsync(Guid bookingId, CancellationToken ct);

    /// <summary>
    /// Locks the event row until the ambient transaction ends, then reads it with its team and answers. Answering and
    /// moving both go through this lock, so an answer can't slip in while the time changes. Only inside
    /// <see cref="IUnitOfWork.ExecuteSeriallyAsync"/>, and after any court lock.
    /// </summary>
    Task<TeamEvent?> GetByIdForUpdateAsync(Guid id, CancellationToken ct);

    /// <summary>Same lock and read for the events linked to a booking, for moving them with it.</summary>
    Task<IReadOnlyList<TeamEvent>> ListByBookingForUpdateAsync(Guid bookingId, CancellationToken ct);

    /// <summary>
    /// Roster places without an answer, over the non-cancelled events of the coach's active teams that start after
    /// <paramref name="fromUtc"/> and before <paramref name="toUtc"/>. Answers of players who left the team don't count.
    /// </summary>
    Task<int> CountMissingAnswersAsync(Guid coachUserId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct);

    /// <summary>
    /// Marks the player's answers to this team's events that start after <paramref name="afterUtc"/> for deletion, in the
    /// same SaveChanges as leaving the team. Locks those events first, like answering does, so it runs only inside
    /// <see cref="IUnitOfWork.ExecuteSeriallyAsync"/>. Answers to events that already started stay as history.
    /// </summary>
    Task RemoveUpcomingAnswersAsync(Guid teamId, Guid playerId, DateTimeOffset afterUtc, CancellationToken ct);

    /// <summary>
    /// Non-cancelled events of one team whose start falls in [fromUtc, toUtc), with their RSVPs. For the RSVP
    /// report (rule 1): the caller passes a toUtc already capped at "now", so an event that hasn't started yet
    /// never counts.
    /// </summary>
    Task<IReadOnlyList<TeamEvent>> ListStartedAsync(Guid teamId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct);

    void Add(TeamEvent teamEvent);
    void AddRsvp(EventRsvp rsvp);
}

public interface IMessageRepository
{
    /// <summary>With its recipients; <paramref name="demoRecipientsOnly"/> leaves only those who are on a demo account's team now.</summary>
    Task<Message?> GetByIdAsync(Guid id, bool demoRecipientsOnly, CancellationToken ct);

    /// <summary>Latest messages. Optional filters: team, and "visible to coach" (sent by them or to a team they coach),
    /// and "demo only" (sent by a demo account, to a demo team or to no team).</summary>
    Task<IReadOnlyList<Message>> ListAsync(Guid? teamId, Guid? visibleToCoachId, bool demoOnly, int take, CancellationToken ct);

    /// <summary>Delivered in-app rows for the given player records (the logged-in player's inbox).</summary>
    /// <summary>True when the sender already sent this exact body since <paramref name="sinceUtc"/> (double-submit guard).</summary>
    Task<bool> RecentDuplicateExistsAsync(Guid senderUserId, Guid? teamId, string body, DateTimeOffset sinceUtc, CancellationToken ct);

    Task<IReadOnlyList<MessageRecipient>> GetInboxAsync(Guid playerId, int take, CancellationToken ct);

    /// <summary>Unread rows among the ones <see cref="GetInboxAsync"/> returns for the same <paramref name="take"/>.</summary>
    Task<int> CountUnreadInboxAsync(Guid playerId, int take, CancellationToken ct);

    Task<MessageRecipient?> GetRecipientAsync(Guid recipientId, CancellationToken ct);

    /// <summary>
    /// Atomically claims due outbox rows (Queued, or Sending whose lease expired) with FOR UPDATE SKIP LOCKED,
    /// marks them Sending with a new lease and returns them tracked. Safe with several API instances.
    /// </summary>
    Task<IReadOnlyList<MessageRecipient>> ClaimOutboxBatchAsync(DateTimeOffset now, TimeSpan lease, int batchSize, CancellationToken ct);

    void Add(Message message);
}

public interface IAiUsageRepository
{
    Task<int> CountSinceAsync(Guid userId, DateTimeOffset sinceUtc, CancellationToken ct);
    void Add(AiUsageLog log);
}

public interface IGameRepository
{
    /// <summary>A team's games, newest first, with each line's player. Read-only.</summary>
    Task<IReadOnlyList<TeamGame>> ListByTeamAsync(Guid teamId, int take, CancellationToken ct);

    /// <summary>The team's games on one day with their stat lines. Read-only.</summary>
    Task<IReadOnlyList<TeamGame>> ListOnDayAsync(Guid teamId, DateOnly playedOn, CancellationToken ct);

    Task<TeamGame?> GetAsync(Guid teamId, Guid gameId, CancellationToken ct);

    /// <summary>All stat lines of games played by the given teams, with the game (for its team). Read-only.</summary>
    Task<IReadOnlyList<PlayerGameStat>> ListLinesAsync(IReadOnlyCollection<Guid> teamIds, CancellationToken ct);

    /// <summary>Roster rows of the given teams with the player. Read-only.</summary>
    Task<IReadOnlyList<TeamMember>> ListMembersAsync(IReadOnlyCollection<Guid> teamIds, CancellationToken ct);

    void Add(TeamGame game);
    void Remove(TeamGame game);
}
