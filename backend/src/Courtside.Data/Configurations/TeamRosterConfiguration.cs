using Courtside.Core.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Courtside.Data.Configurations;

internal sealed class PlayerConfiguration : IEntityTypeConfiguration<Player>
{
    public void Configure(EntityTypeBuilder<Player> builder)
    {
        builder.ToTable("Players");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.FullName).HasMaxLength(100).IsRequired();
        builder.Property(p => p.PhoneE164).HasMaxLength(16).IsRequired();
        builder.HasIndex(p => p.PhoneE164);
        builder.Property(p => p.Email).HasMaxLength(254);
        builder.Property(p => p.GuardianName).HasMaxLength(100);
        builder.Property(p => p.GuardianPhoneE164).HasMaxLength(16);

        // One app account maps to at most one player record (partial unique: many players have no account).
        builder.HasIndex(p => p.UserId).IsUnique().HasFilter("\"UserId\" IS NOT NULL");
        builder.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
    public void Configure(EntityTypeBuilder<TeamMember> builder)
    {
        builder.ToTable("TeamMembers", t => t.HasCheckConstraint("CK_TeamMembers_Jersey", "\"JerseyNumber\" IS NULL OR \"JerseyNumber\" BETWEEN 0 AND 99"));
        builder.HasKey(m => new { m.TeamId, m.PlayerId });
        builder.Property(m => m.Role).HasConversion<short>();

        // A jersey number is unique within a team, but many players may have none.
        builder.HasIndex(m => new { m.TeamId, m.JerseyNumber }).IsUnique().HasFilter("\"JerseyNumber\" IS NOT NULL");
        builder.HasIndex(m => m.PlayerId);

        builder.HasOne(m => m.Team).WithMany().HasForeignKey(m => m.TeamId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(m => m.Player).WithMany(p => p.Memberships).HasForeignKey(m => m.PlayerId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class TeamEventConfiguration : IEntityTypeConfiguration<TeamEvent>
{
    public void Configure(EntityTypeBuilder<TeamEvent> builder)
    {
        builder.ToTable("TeamEvents", t => t.HasCheckConstraint("CK_TeamEvents_Range", "\"EndUtc\" > \"StartUtc\""));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Type).HasConversion<short>();
        builder.Property(e => e.Title).HasMaxLength(100).IsRequired();
        builder.Property(e => e.Location).HasMaxLength(100);
        builder.HasIndex(e => new { e.TeamId, e.StartUtc });
        builder.HasIndex(e => e.BookingId);

        builder.HasOne(e => e.Team).WithMany().HasForeignKey(e => e.TeamId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Booking>().WithMany().HasForeignKey(e => e.BookingId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(e => e.Rsvps).WithOne(r => r.Event).HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class EventRsvpConfiguration : IEntityTypeConfiguration<EventRsvp>
{
    public void Configure(EntityTypeBuilder<EventRsvp> builder)
    {
        builder.ToTable("EventRsvps");
        builder.HasKey(r => new { r.EventId, r.PlayerId });
        builder.Property(r => r.Status).HasConversion<short>();
        builder.HasOne(r => r.Player).WithMany().HasForeignKey(r => r.PlayerId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("Messages");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Subject).HasMaxLength(120);
        builder.Property(m => m.Body).HasMaxLength(2000).IsRequired();
        builder.HasIndex(m => new { m.TeamId, m.CreatedAt });
        builder.HasIndex(m => m.SenderUserId);
        builder.HasOne(m => m.Sender).WithMany().HasForeignKey(m => m.SenderUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.Team).WithMany().HasForeignKey(m => m.TeamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(m => m.Recipients).WithOne(r => r.Message).HasForeignKey(r => r.MessageId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class MessageRecipientConfiguration : IEntityTypeConfiguration<MessageRecipient>
{
    public void Configure(EntityTypeBuilder<MessageRecipient> builder)
    {
        builder.ToTable("MessageRecipients");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Channel).HasConversion<short>();
        builder.Property(r => r.Status).HasConversion<short>();
        builder.Property(r => r.Destination).HasMaxLength(254);
        builder.Property(r => r.ProviderMessageId).HasMaxLength(100);
        builder.Property(r => r.Error).HasMaxLength(300);

        // The outbox worker's query: due rows by status and time.
        builder.HasIndex(r => new { r.Status, r.NextAttemptAt });
        builder.HasIndex(r => new { r.PlayerId, r.Channel });
        builder.HasIndex(r => new { r.MessageId, r.PlayerId, r.Channel }).IsUnique();
        builder.HasOne(r => r.Player).WithMany().HasForeignKey(r => r.PlayerId).OnDelete(DeleteBehavior.Restrict);
    }
}
