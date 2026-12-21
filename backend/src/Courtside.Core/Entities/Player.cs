using Courtside.Core.Enums;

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

    /// <summary>Who gave the messaging consent (null while there is none).</summary>
    public ConsentGivenBy? ConsentGivenBy { get; set; }

    /// <summary>The coach or admin who recorded the consent, as proof of who collected it. Kept as a plain id (no FK).</summary>
    public Guid? ConsentRecordedByUserId { get; set; }

    /// <summary>When the coach confirmed the player (or guardian) was told what is stored and why (Privacy Protection Law, section 11).</summary>
    public DateTimeOffset? PrivacyNoticeAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<TeamMember> Memberships { get; } = [];
}
