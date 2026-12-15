using Courtside.Core.Entities;

using Microsoft.EntityFrameworkCore;

namespace Courtside.Data.Persistence;

public sealed class CourtsideDbContext(DbContextOptions<CourtsideDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Court> Courts => Set<Court>();
    public DbSet<HallSettings> HallSettings => Set<HallSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Entity configurations live in IEntityTypeConfiguration<T> classes in this assembly (one per entity).
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CourtsideDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
