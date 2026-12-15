using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Courtside.Data.Persistence;

/// <summary>Used only by `dotnet ef` to create migrations; never at runtime.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CourtsideDbContext>
{
    public CourtsideDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("COURTSIDE_DESIGN_DB")
            ?? "Host=localhost;Port=5432;Database=courtside;Username=courtside;Password=courtside_dev";
        var options = new DbContextOptionsBuilder<CourtsideDbContext>().UseNpgsql(connectionString).Options;
        return new CourtsideDbContext(options);
    }
}
