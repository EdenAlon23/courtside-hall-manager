using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Abstractions.Security;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Users;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Auth;

internal sealed class AuthService(
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IAccessTokenIssuer accessTokenIssuer,
    IRefreshTokenFactory refreshTokenFactory,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator,
    IValidator<UpdateProfileRequest> profileValidator,
    IValidator<ChangePasswordRequest> passwordValidator,
    IAuditTrail audit,
    IClock clock) : IAuthService
{
    public static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

    /// <summary>How long a just-rotated refresh token is still honored for a racing sibling request.</summary>
    public static readonly TimeSpan ConcurrentRefreshGrace = TimeSpan.FromSeconds(2);

    // A real hash of a random value: verifying against it when the e-mail is unknown keeps response time
    // the same as for a wrong password, so attackers cannot discover which e-mails are registered.
    private static readonly Lazy<string> DummyHash = new(() => new Security.Argon2PasswordHasher().Hash(Guid.NewGuid().ToString()));

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, string? ipAddress, CancellationToken ct)
    {
        await registerValidator.EnsureValidAsync(request, ct);

        var email = NormalizeEmail(request.Email);
        if (await users.EmailExistsAsync(email, ct))
        {
            throw new ConflictException("An account with this e-mail already exists.");
        }

        var now = clock.UtcNow;
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            FullName = request.FullName.Trim(),
            Email = email,
            PhoneE164 = PhoneNumbers.NormalizeIsraeli(request.Phone),
            PasswordHash = passwordHasher.Hash(request.Password),
            // Self-registration always yields a Player. Coach/Admin are granted by an Admin (least privilege).
            Role = UserRole.Player,
            CreatedAt = now,
            UpdatedAt = now,
            LastLoginAt = now,
            PrivacyAcceptedAt = now,
        };
        users.Add(user);
        audit.Record(AuditActions.Register, nameof(User), user.Id.ToString(), userId: user.Id);

        var result = IssueTokens(user, ipAddress, now);
        await unitOfWork.SaveChangesAsync(ct);
        return result;
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct)
    {
        await loginValidator.EnsureValidAsync(request, ct);

        var now = clock.UtcNow;
        var user = await users.GetByEmailAsync(NormalizeEmail(request.Email), ct);
        if (user is null)
        {
            passwordHasher.Verify(request.Password, DummyHash.Value);
            // No e-mail in the trail: a typo'd address is someone's personal data too. The IP is enough to spot guessing.
            await audit.RecordNowAsync(AuditActions.LoginFailed, nameof(User), null, ct, new { reason = "unknown-account" });
            throw new AuthenticationFailedException();
        }

        if (user.IsLockedOut(now))
        {
            throw new AccountLockedException(user.LockoutEndUtc!.Value);
        }

        if (!passwordHasher.Verify(request.Password, user.PasswordHash) || !user.IsActive)
        {
            // The public demo logins are never locked: anyone could otherwise lock them for everyone with five
            // wrong passwords (for example during a presentation). The per-IP auth rate limit still applies.
            if (!user.IsSharedDemo)
            {
                user.RegisterFailedLogin(now);
                if (user.IsLockedOut(now))
                {
                    audit.Record(AuditActions.AccountLocked, nameof(User), user.Id.ToString(), userId: user.Id);
                }
            }
            audit.Record(AuditActions.LoginFailed, nameof(User), user.Id.ToString(), new { reason = user.IsActive ? "wrong-password" : "inactive" }, user.Id);
            await unitOfWork.SaveChangesAsync(ct);
            throw new AuthenticationFailedException();
        }

        user.RegisterSuccessfulLogin(now);
        audit.Record(AuditActions.LoginSucceeded, nameof(User), user.Id.ToString(), userId: user.Id);
        var result = IssueTokens(user, ipAddress, now);
        await unitOfWork.SaveChangesAsync(ct);
        return result;
    }

    public async Task<AuthResult> RefreshAsync(string rawRefreshToken, string? ipAddress, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var stored = await refreshTokens.GetByHashAsync(refreshTokenFactory.Hash(rawRefreshToken), ct)
            ?? throw new AuthenticationFailedException("Session expired.");

        var user = stored.User;
        if (user is null || !user.IsActive || stored.ExpiresAt <= now)
        {
            throw new AuthenticationFailedException("Session expired.");
        }

        if (stored.RevokedAt is { } revokedAt)
        {
            // Rotated a moment ago by a sibling request (two tabs reloading together): give this one its own session.
            if (stored.ReplacedByTokenId is not null && now - revokedAt <= ConcurrentRefreshGrace)
            {
                var sibling = IssueTokens(user, ipAddress, now);
                await unitOfWork.SaveChangesAsync(ct);
                return sibling;
            }

            // Reuse of a token rotated long ago, or of a signed-out one, means it was likely stolen: end every session.
            await refreshTokens.RevokeAllForUserAsync(stored.UserId, now, ct);
            throw new AuthenticationFailedException("Session expired.");
        }

        // Insert the new token first, then claim the old one with a conditional UPDATE. Of two racing requests exactly
        // one claims it; the row lock makes the other re-check RevokedAt and get 0 rows.
        var result = IssueTokens(user, ipAddress, now, out var replacement);
        await unitOfWork.SaveChangesAsync(ct);
        if (await refreshTokens.TryRotateAsync(stored.Id, replacement.Id, now, ct))
        {
            return result;
        }

        if (await refreshTokens.WasRotatedAsync(stored.Id, ct))
        {
            return result; // lost the race to a sibling tab: keep this freshly issued session
        }

        // Lost to a sign-out or "sign out everywhere": the new token must not outlive it.
        replacement.RevokedAt = now;
        await unitOfWork.SaveChangesAsync(ct);
        throw new AuthenticationFailedException("Session expired.");
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(rawRefreshToken))
        {
            return;
        }

        var stored = await refreshTokens.GetByHashAsync(refreshTokenFactory.Hash(rawRefreshToken), ct);
        if (stored is { RevokedAt: null })
        {
            stored.RevokedAt = clock.UtcNow;
            await unitOfWork.SaveChangesAsync(ct);
        }
    }

    public async Task<UserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException(nameof(User), userId);
        return user.ToDto();
    }

    public async Task<UserDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct)
    {
        await profileValidator.EnsureValidAsync(request, ct);
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException(nameof(User), userId);
        EnsureNotSharedDemo(user);

        user.FullName = request.FullName.Trim();
        user.PhoneE164 = PhoneNumbers.NormalizeIsraeli(request.Phone);
        user.UpdatedAt = clock.UtcNow;
        audit.Record(AuditActions.ProfileUpdated, nameof(User), user.Id.ToString(), userId: user.Id);
        await unitOfWork.SaveChangesAsync(ct);
        return user.ToDto();
    }

    public async Task<AuthResult> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, string? ipAddress, CancellationToken ct)
    {
        await passwordValidator.EnsureValidAsync(request, ct);
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException(nameof(User), userId);
        EnsureNotSharedDemo(user);

        // A wrong current password is a field error (400), not 401: the caller is signed in, and a 401 would make
        // the client try to refresh the session. It still counts toward the lockout, like a failed login.
        var now = clock.UtcNow;
        if (user.IsLockedOut(now))
        {
            throw new AccountLockedException(user.LockoutEndUtc!.Value);
        }

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            user.RegisterFailedLogin(now);
            audit.Record(AuditActions.LoginFailed, nameof(User), user.Id.ToString(), new { reason = "wrong-current-password" }, user.Id);
            await unitOfWork.SaveChangesAsync(ct);
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["currentPassword"] = ["Current password is incorrect."],
            });
        }

        user.PasswordHash = passwordHasher.Hash(request.NewPassword);
        user.UpdatedAt = now;
        // Anyone holding an old session (a lost phone, a shared computer) is signed out; this browser gets new tokens.
        await refreshTokens.RevokeAllForUserAsync(user.Id, now, ct);
        audit.Record(AuditActions.PasswordChanged, nameof(User), user.Id.ToString(), userId: user.Id);
        var result = IssueTokens(user, ipAddress, now);
        await unitOfWork.SaveChangesAsync(ct);
        return result;
    }

    /// <summary>The demo logins are shared by everyone who tries the live site, so they stay as seeded.</summary>
    private static void EnsureNotSharedDemo(User user)
    {
        if (user.IsSharedDemo)
        {
            throw new ForbiddenException(ServerText.Localize(ServerText.DemoReadOnly));
        }
    }

    internal static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private AuthResult IssueTokens(User user, string? ipAddress, DateTimeOffset now) =>
        IssueTokens(user, ipAddress, now, out _);

    private AuthResult IssueTokens(User user, string? ipAddress, DateTimeOffset now, out RefreshToken refreshToken)
    {
        var (accessToken, accessExpires) = accessTokenIssuer.Issue(user);
        var (raw, hash) = refreshTokenFactory.Create();
        refreshToken = new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            TokenHash = hash,
            CreatedAt = now,
            ExpiresAt = now.Add(RefreshTokenLifetime),
            CreatedByIp = ipAddress,
        };
        refreshTokens.Add(refreshToken);

        return new AuthResult(new AuthResponse(accessToken, accessExpires, user.ToDto()), raw, refreshToken.ExpiresAt);
    }
}
