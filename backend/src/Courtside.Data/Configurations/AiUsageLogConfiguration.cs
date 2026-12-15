using Courtside.Core.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Courtside.Data.Configurations;

internal sealed class AiUsageLogConfiguration : IEntityTypeConfiguration<AiUsageLog>
{
    public void Configure(EntityTypeBuilder<AiUsageLog> builder)
    {
        builder.ToTable("AiUsageLogs");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Feature).HasConversion<short>();
        builder.Property(l => l.Provider).HasMaxLength(60).IsRequired();

        // The quota check is "count this user's rows since midnight", so (UserId, CreatedAt) serves it as a range scan.
        builder.HasIndex(l => new { l.UserId, l.CreatedAt });
        builder.HasOne<User>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
