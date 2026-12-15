namespace Courtside.Core.Entities;

/// <summary>
/// A person on one or more rosters. Players do not need an app account (most youth players never log in);
/// when they do, <see cref="UserId"/> links the roster entry to the login so they see their inbox and events.
/// </summary>
public sealed class Player
{
    public Guid Id { get; set; }
    public required string FullName { get; set; }

    /// <summary>E.164, e.g. +972501234567. Not unique: siblings often share a parent's phone.</summary>
    public required string PhoneE164 { get; set; }

    public string? Email { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? GuardianName { get; set; }
    public string? GuardianPhoneE164 { get; set; }
    public Guid? UserId { get; set; }
    public User? User { get; set; }

    /// <summary>BR-06: SMS/WhatsApp only with explicit consent (Israeli Communications Law, section 30A).</summary>
    public bool ConsentMessaging { get; set; }

    public DateTimeOffset? ConsentAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<TeamMember> Memberships { get; } = [];
}
