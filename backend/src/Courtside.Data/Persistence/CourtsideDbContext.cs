using Courtside.Core.Entities;

using Microsoft.EntityFrameworkCore;

namespace Courtside.Data.Persistence;

public sealed class CourtsideDbContext(DbContextOptions<CourtsideDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Court> Courts => Set<Court>();
    public DbSet<HallSettings> HallSettings => Set<HallSettings>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamImage> TeamImages => Set<TeamImage>();
    public DbSet<RecurringSeries> RecurringSeries => Set<RecurringSeries>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Player> Players => Set<Player>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<TeamGame> TeamGames => Set<TeamGame>();
    public DbSet<PlayerGameStat> PlayerGameStats => Set<PlayerGameStat>();
    public DbSet<TeamEvent> TeamEvents => Set<TeamEvent>();
    public DbSet<EventRsvp> EventRsvps => Set<EventRsvp>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<MessageRecipient> MessageRecipients => Set<MessageRecipient>();
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // btree_gist lets a GiST index combine "=" on CourtId with "&&" on the time range (EX_Bookings_NoOverlap).
        modelBuilder.HasPostgresExtension("btree_gist");

        // Entity configurations live in IEntityTypeConfiguration<T> classes in this assembly (one per entity).
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CourtsideDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
