using Courtside.Core.Enums;

namespace Courtside.Core.Entities;

public sealed class User
{
    public const int MaxFailedLogins = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public Guid Id { get; set; }
    public required string FullName { get; set; }

    /// <summary>Always stored lower-cased and trimmed so the unique index is effectively case-insensitive.</summary>
    public required string Email { get; set; }

    /// <summary>E.164 format, e.g. +972501234567.</summary>
    public string? PhoneE164 { get; set; }

    public required string PasswordHash { get; set; }
    public UserRole Role { get; set; } = UserRole.Player;
    public bool IsActive { get; set; } = true;
    public int FailedLoginCount { get; set; }
    public DateTimeOffset? LockoutEndUtc { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; } = [];

    /// <summary>The seeded demo logins are shared by every visitor of the live site, so they stay exactly as seeded.</summary>
    public const string SharedDemoDomain = "@courtside.demo";

    /// <summary>True for the public demo accounts (not mapped to a column).</summary>
    public bool IsSharedDemo => Email.EndsWith(SharedDemoDomain, StringComparison.Ordinal);

    public bool IsLockedOut(DateTimeOffset now) => LockoutEndUtc is { } end && end > now;

    public void RegisterFailedLogin(DateTimeOffset now)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= MaxFailedLogins)
        {
            LockoutEndUtc = now.Add(LockoutDuration);
            FailedLoginCount = 0;
        }
        UpdatedAt = now;
    }

    public void RegisterSuccessfulLogin(DateTimeOffset now)
    {
        FailedLoginCount = 0;
        LockoutEndUtc = null;
        LastLoginAt = now;
        UpdatedAt = now;
    }
}
