using Microsoft.EntityFrameworkCore;

namespace Courtside.Data.Persistence;

public sealed class CourtsideDbContext(DbContextOptions<CourtsideDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Entity configurations live in IEntityTypeConfiguration<T> classes in this assembly (one per entity).
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CourtsideDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
