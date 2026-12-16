using Courtside.Core.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Courtside.Data.Configurations;

internal sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.ToTable("Teams", t => t.HasCheckConstraint("CK_Teams_Color", "\"Color\" ~ '^#[0-9A-Fa-f]{6}$'"));
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(80).IsRequired();
        builder.HasIndex(t => t.Name).IsUnique();
        builder.Property(t => t.AgeGroup).HasMaxLength(30);
        builder.Property(t => t.Color).HasMaxLength(7).IsFixedLength().IsRequired();
        builder.HasIndex(t => t.CoachUserId);

        // Restrict: a coach with teams cannot be hard-deleted; deactivate the user instead.
        builder.HasOne(t => t.Coach).WithMany().HasForeignKey(t => t.CoachUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TeamImageConfiguration : IEntityTypeConfiguration<TeamImage>
{
    public void Configure(EntityTypeBuilder<TeamImage> builder)
    {
        builder.ToTable("TeamImages", t =>
        {
            t.HasCheckConstraint("CK_TeamImages_ContentType", "\"ContentType\" IN ('image/png', 'image/jpeg', 'image/webp')");
            t.HasCheckConstraint("CK_TeamImages_Size", $"octet_length(\"Content\") <= {TeamImage.MaxBytes}");
        });
        builder.HasKey(i => i.TeamId);
        builder.Property(i => i.Content).IsRequired();
        builder.Property(i => i.ContentType).HasMaxLength(20).IsRequired();
        builder.HasOne<Team>().WithOne().HasForeignKey<TeamImage>(i => i.TeamId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class RecurringSeriesConfiguration : IEntityTypeConfiguration<RecurringSeries>
{
    public void Configure(EntityTypeBuilder<RecurringSeries> builder)
    {
        builder.ToTable("RecurringSeries", t =>
        {
            t.HasCheckConstraint("CK_RecurringSeries_Dates", "\"ToDate\" >= \"FromDate\"");
            t.HasCheckConstraint("CK_RecurringSeries_Duration", "\"DurationMinutes\" > 0");
            t.HasCheckConstraint("CK_RecurringSeries_Area", "\"Area\" IN (0, 1, 2)");
        });
        builder.HasKey(s => s.Id);
        builder.Property(s => s.DayOfWeek).HasConversion<short>();
        builder.Property(s => s.Area).HasConversion<short>();
        builder.HasOne<Court>().WithMany().HasForeignKey(s => s.CourtId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Team>().WithMany().HasForeignKey(s => s.TeamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(s => s.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    /// <summary>Name of the GiST exclusion constraint created by raw SQL in the migration (EF cannot model it).</summary>
    public const string NoOverlapConstraint = "EX_Bookings_NoOverlap";

    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings", t =>
        {
            t.HasCheckConstraint("CK_Bookings_Range", "\"EndUtc\" > \"StartUtc\"");
            t.HasCheckConstraint("CK_Bookings_Price", "\"Price\" >= 0");
            t.HasCheckConstraint("CK_Bookings_Area", "\"Area\" IN (0, 1, 2)");
        });
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Status).HasConversion<short>();
        builder.Property(b => b.Area).HasConversion<short>();
        builder.Property(b => b.Price).HasPrecision(10, 2);
        builder.Property(b => b.Notes).HasMaxLength(500);
        builder.Property(b => b.CancellationReason).HasMaxLength(300);
        builder.Property(b => b.Version).IsRowVersion();
        builder.Ignore(b => b.IsActive);

        builder.HasIndex(b => new { b.CourtId, b.StartUtc });
        builder.HasIndex(b => new { b.TeamId, b.StartUtc });
        builder.HasIndex(b => b.BookedByUserId);
        builder.HasIndex(b => b.SeriesId);

        // Restrict everywhere: bookings are financial records (7-year retention), so deleting a court/team/user must not cascade.
        builder.HasOne(b => b.Court).WithMany().HasForeignKey(b => b.CourtId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Team).WithMany().HasForeignKey(b => b.TeamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.BookedBy).WithMany().HasForeignKey(b => b.BookedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Series).WithMany().HasForeignKey(b => b.SeriesId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(b => b.Payments).WithOne(p => p.Booking).HasForeignKey(p => p.BookingId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments", t => t.HasCheckConstraint("CK_Payments_Amount", "\"Amount\" > 0"));
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Amount).HasPrecision(10, 2);
        builder.Property(p => p.Method).HasConversion<short>();
        builder.Property(p => p.Reference).HasMaxLength(100);
        builder.HasIndex(p => p.BookingId);
        builder.HasOne<User>().WithMany().HasForeignKey(p => p.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
