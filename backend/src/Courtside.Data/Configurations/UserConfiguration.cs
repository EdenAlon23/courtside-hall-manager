using Courtside.Core.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Courtside.Data.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.FullName).HasMaxLength(100).IsRequired();
        builder.Property(u => u.Email).HasMaxLength(254).IsRequired();
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.PhoneE164).HasMaxLength(16);
        builder.Property(u => u.PasswordHash).HasMaxLength(200).IsRequired();
        builder.Property(u => u.Role).HasConversion<short>();
        builder.HasIndex(u => u.Role);

        builder.HasMany(u => u.RefreshTokens)
            .WithOne(t => t.User)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.TokenHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => new { t.UserId, t.RevokedAt });
        builder.Property(t => t.CreatedByIp).HasMaxLength(45);
    }
}

internal sealed class CourtConfiguration : IEntityTypeConfiguration<Court>
{
    public void Configure(EntityTypeBuilder<Court> builder)
    {
        builder.ToTable("Courts", t =>
        {
            t.HasCheckConstraint("CK_Courts_HourlyRate_Positive", "\"HourlyRate\" > 0");
            t.HasCheckConstraint("CK_Courts_PeakRate", "\"PeakHourlyRate\" IS NULL OR \"PeakHourlyRate\" >= \"HourlyRate\"");
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).HasMaxLength(60).IsRequired();
        builder.HasIndex(c => c.Name).IsUnique();
        builder.Property(c => c.Description).HasMaxLength(300);
        // Existing courts become splittable; the default also covers rows inserted by older code.
        builder.Property(c => c.AllowsHalfBooking).HasDefaultValue(true);
        builder.Property(c => c.HourlyRate).HasPrecision(10, 2);
        builder.Property(c => c.PeakHourlyRate).HasPrecision(10, 2);
    }
}

internal sealed class HallSettingsConfiguration : IEntityTypeConfiguration<HallSettings>
{
    public void Configure(EntityTypeBuilder<HallSettings> builder)
    {
        builder.ToTable("HallSettings", t => t.HasCheckConstraint("CK_HallSettings_Singleton", "\"Id\" = 1"));
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Name).HasMaxLength(100).IsRequired();
        builder.Property(s => s.TimeZoneId).HasMaxLength(64).IsRequired();
        builder.Property(s => s.Address).HasMaxLength(200);

        // The singleton row exists from the first migration, so GET /hall-settings never has to handle "missing".
        builder.HasData(new HallSettings
        {
            Id = HallSettings.SingletonId,
            Name = "Courtside Demo Arena",
            // City only: demo data stays fictional; the admin sets the real street address in Hall settings.
            Address = "ראשון לציון",
            UpdatedAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
        });
    }
}
