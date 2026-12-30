using Microsoft.EntityFrameworkCore;

namespace Courtside.Data.Persistence;

/// <summary>
/// The transaction-level advisory locks that make booking writes on one court queue up. Always taken in the same order,
/// so two writes that touch the same courts cannot deadlock on the locks themselves.
/// </summary>
internal static class CourtLocks
{
    // Namespace, so these keys never meet another feature's advisory locks.
    private const int LockNamespace = 0x0C0B_0001;

    public static async Task AcquireAsync(CourtsideDbContext db, IEnumerable<Guid> courtIds, CancellationToken ct)
    {
        foreach (var key in courtIds.Select(Key).Distinct().Order())
        {
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({LockNamespace}, {key})", ct);
        }
    }

    // A stable 32-bit key per court; a collision only makes two courts share a queue, never breaks correctness.
    private static int Key(Guid courtId)
    {
        Span<byte> bytes = stackalloc byte[16];
        courtId.TryWriteBytes(bytes);
        return BitConverter.ToInt32(bytes[..4]) ^ BitConverter.ToInt32(bytes[4..8])
            ^ BitConverter.ToInt32(bytes[8..12]) ^ BitConverter.ToInt32(bytes[12..]);
    }
}
