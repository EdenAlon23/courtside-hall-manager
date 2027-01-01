using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Data.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Courtside.Data.Repositories;

internal sealed class PrivacyRepository(CourtsideDbContext db) : IPrivacyRepository
{
    public async Task<MyDataExportDto> BuildExportAsync(User user, DateTimeOffset generatedAt, CancellationToken ct)
    {
        var isDemo = user.IsSharedDemo;
        var cards = await db.Players.AsNoTracking()
            .Where(p => p.UserId == user.Id)
            .Select(p => new ExportPlayerCardDto(
                p.Id, p.FullName, p.PhoneE164, p.Email, p.BirthDate, p.GuardianName, p.GuardianPhoneE164,
                p.ConsentMessaging, p.ConsentAt, p.ConsentGivenBy,
                p.Memberships.Select(m => m.Team!.Name).ToList()))
            .ToListAsync(ct);
        var playerIds = cards.Select(c => c.Id).ToList();

        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => b.BookedByUserId == user.Id)
            .OrderByDescending(b => b.StartUtc)
            .Select(b => new ExportBookingDto(b.Id, b.Court!.Name, b.Team != null ? b.Team.Name : null, b.StartUtc, b.EndUtc, b.Status, b.Price,
                !isDemo || b.TeamId == null || b.Team!.Coach!.Email.EndsWith(User.SharedDemoDomain) ? b.Notes : null,
                !isDemo || b.TeamId == null || b.Team!.Coach!.Email.EndsWith(User.SharedDemoDomain) ? b.CancellationReason : null))
            .ToListAsync(ct);

        var sent = await db.Messages.AsNoTracking()
            .Where(m => m.SenderUserId == user.Id)
            .Where(m => !isDemo || m.TeamId == null || m.Team!.Coach!.Email.EndsWith(User.SharedDemoDomain))
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => new ExportMessageDto(m.CreatedAt, m.Team != null ? m.Team.Name : null, m.Subject, m.Body))
            .ToListAsync(ct);

        var received = await db.MessageRecipients.AsNoTracking()
            .Where(r => playerIds.Contains(r.PlayerId) && r.Channel == NotificationChannel.InApp)
            .OrderByDescending(r => r.Message!.CreatedAt)
            .Select(r => new ExportMessageDto(r.Message!.CreatedAt, r.Message.Team != null ? r.Message.Team.Name : null, r.Message.Subject, r.Message.Body))
            .ToListAsync(ct);

        var rsvps = await db.EventRsvps.AsNoTracking()
            .Where(r => playerIds.Contains(r.PlayerId))
            .OrderByDescending(r => r.Event!.StartUtc)
            .Select(r => new ExportRsvpDto(r.Event!.Title, r.Event.StartUtc, r.Status))
            .ToListAsync(ct);

        var aiRequests = await db.AiUsageLogs.CountAsync(l => l.UserId == user.Id, ct);

        var profile = new ExportProfileDto(user.Id, user.FullName, user.Email, user.PhoneE164, user.Role, user.CreatedAt, user.LastLoginAt, user.PrivacyAcceptedAt);
        return new MyDataExportDto(generatedAt, profile, cards, bookings, sent, received, rsvps, aiRequests);
    }

    public async Task DeleteUserTracesAsync(Guid userId, CancellationToken ct)
    {
        await db.RefreshTokens.Where(t => t.UserId == userId).ExecuteDeleteAsync(ct);
        await db.AiUsageLogs.Where(l => l.UserId == userId).ExecuteDeleteAsync(ct);
    }

    public Task ClearPrivateBookingTextAsync(Guid userId, DateTimeOffset now, CancellationToken ct) =>
        db.Bookings
            .Where(b => b.BookedByUserId == userId && b.TeamId == null && (b.Notes != null || b.CancellationReason != null))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.Notes, (string?)null)
                .SetProperty(b => b.CancellationReason, (string?)null)
                .SetProperty(b => b.UpdatedAt, now), ct);

    public async Task<RetentionResult> PurgeAsync(
        DateTimeOffset tokensExpiredBefore, DateTimeOffset messagesBefore, DateTimeOffset aiLogsBefore, DateTimeOffset orphansUntouchedSince,
        DateTimeOffset auditBefore, CancellationToken ct)
    {
        var tokens = await db.RefreshTokens.Where(t => t.ExpiresAt < tokensExpiredBefore).ExecuteDeleteAsync(ct);

        // Recipients cascade with their message.
        var messages = await db.Messages.Where(m => m.CreatedAt < messagesBefore).ExecuteDeleteAsync(ct);

        var aiLogs = await db.AiUsageLogs.Where(l => l.CreatedAt < aiLogsBefore).ExecuteDeleteAsync(ct);

        // Player cards left on no team and with no app account: nobody uses them anymore, so the personal data goes.
        var orphans = db.Players.Where(p => p.UserId == null && !p.Memberships.Any() && p.UpdatedAt < orphansUntouchedSince);
        await db.MessageRecipients.Where(r => orphans.Select(p => p.Id).Contains(r.PlayerId)).ExecuteDeleteAsync(ct);
        var orphanPlayers = await orphans.ExecuteDeleteAsync(ct);

        // The append-only trigger allows exactly this: deleting rows past the 12-month retention period.
        var audit = await db.AuditLogs.Where(a => a.OccurredAt < auditBefore).ExecuteDeleteAsync(ct);

        return new RetentionResult(tokens, messages, aiLogs, orphanPlayers, audit);
    }
}
