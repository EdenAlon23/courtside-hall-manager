using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Courtside.Core.Enums;

namespace Courtside.Data.Seed;

/// <summary>
/// The demo hall's fixed week, and the pure decisions around it (ids, who paid, who answered). Everything here is a
/// function of the date and the slot, never of "now" or a random generator, so every run plans exactly the same rows.
/// </summary>
public static class DemoScheduleTemplate
{
    public const int DaysBack = 28;
    public const int DaysAhead = 14;

    /// <summary>Players start answering a practice this many days before it.</summary>
    public const int AnswerDaysAhead = 7;

    /// <summary>One weekly booking. <paramref name="Team"/> is an index into the demo teams, or null for a private booking.</summary>
    public sealed record Slot(DayOfWeek Day, int Court, CourtArea Area, TimeOnly Start, int Minutes, int? Team)
    {
        /// <summary>Part of the row ids: changing a slot's court, area or time makes it a new slot, reordering the list does not.</summary>
        public string Key => string.Create(CultureInfo.InvariantCulture, $"{Court}-{Area}-{Start:HHmm}");
    }

    private const int Youth = 0;
    private const int Seniors = 1;

    // Court 2 is the small one and can only be booked whole. Most evenings keep several free hours on every court.
    public static readonly IReadOnlyList<Slot> Week =
    [
        At(DayOfWeek.Sunday, 0, CourtArea.Full, 8, 0, 60, null),
        At(DayOfWeek.Sunday, 0, CourtArea.Full, 17, 0, 90, Youth),
        At(DayOfWeek.Sunday, 2, CourtArea.Full, 18, 0, 60, null),
        At(DayOfWeek.Sunday, 1, CourtArea.Full, 20, 0, 120, Seniors),

        At(DayOfWeek.Monday, 2, CourtArea.Full, 16, 0, 60, null),
        At(DayOfWeek.Monday, 0, CourtArea.HalfA, 17, 0, 90, Youth),
        At(DayOfWeek.Monday, 0, CourtArea.HalfB, 17, 0, 90, null),
        At(DayOfWeek.Monday, 1, CourtArea.Full, 19, 0, 60, null),
        At(DayOfWeek.Monday, 0, CourtArea.Full, 20, 0, 90, Seniors),

        At(DayOfWeek.Tuesday, 2, CourtArea.Full, 9, 0, 120, null),
        At(DayOfWeek.Tuesday, 1, CourtArea.Full, 16, 30, 90, Youth),
        At(DayOfWeek.Tuesday, 0, CourtArea.Full, 18, 0, 60, null),
        At(DayOfWeek.Tuesday, 1, CourtArea.Full, 20, 0, 90, Seniors),

        At(DayOfWeek.Wednesday, 0, CourtArea.Full, 17, 0, 120, Youth),
        At(DayOfWeek.Wednesday, 1, CourtArea.HalfA, 18, 0, 60, null),
        At(DayOfWeek.Wednesday, 1, CourtArea.HalfB, 18, 0, 60, null),
        At(DayOfWeek.Wednesday, 2, CourtArea.Full, 19, 0, 60, null),

        At(DayOfWeek.Thursday, 0, CourtArea.Full, 8, 0, 60, null),
        At(DayOfWeek.Thursday, 2, CourtArea.Full, 17, 0, 60, null),
        At(DayOfWeek.Thursday, 1, CourtArea.HalfA, 18, 0, 90, Youth),
        At(DayOfWeek.Thursday, 1, CourtArea.HalfB, 18, 0, 90, null),
        At(DayOfWeek.Thursday, 0, CourtArea.Full, 20, 0, 120, Seniors),

        At(DayOfWeek.Friday, 0, CourtArea.Full, 9, 0, 120, null),
        At(DayOfWeek.Friday, 1, CourtArea.Full, 10, 0, 90, Seniors),
        At(DayOfWeek.Friday, 2, CourtArea.Full, 16, 0, 60, null),
        At(DayOfWeek.Friday, 0, CourtArea.Full, 16, 30, 90, null),

        At(DayOfWeek.Saturday, 0, CourtArea.Full, 10, 0, 120, null),
        At(DayOfWeek.Saturday, 1, CourtArea.Full, 17, 0, 120, null),
        At(DayOfWeek.Saturday, 2, CourtArea.Full, 19, 0, 60, null),
        At(DayOfWeek.Saturday, 0, CourtArea.Full, 20, 0, 90, Seniors),
    ];

    public static IEnumerable<Slot> For(DateOnly date) => Week.Where(s => s.Day == date.DayOfWeek);

    public static Guid BookingId(DateOnly date, Slot slot) => RowId("booking", date, slot);

    public static Guid EventId(DateOnly date, Slot slot) => RowId("event", date, slot);

    public static Guid PaymentId(DateOnly date, Slot slot) => RowId("payment", date, slot);

    /// <summary>About nine in ten bookings are paid in full; the rest keep the debts report short but not empty.</summary>
    public static bool IsPaid(Guid bookingId) => Roll("paid", bookingId, Guid.Empty) >= 10;

    public static PaymentMethod MethodFor(Guid bookingId) => (PaymentMethod)(1 + (Roll("method", bookingId, Guid.Empty) % 4));

    /// <summary>
    /// A player's answer, or null for "did not answer". Each player has their own habits (65-94% answered, 60-89% of the
    /// answers are "going"). Before the event only a few have answered; those stay the same once it has started.
    /// </summary>
    public static RsvpStatus? AnswerFor(Guid eventId, Guid playerId, bool hasStarted)
    {
        var answers = 65 + (Roll("answers", playerId, Guid.Empty) % 30);
        if (Roll("answered", eventId, playerId) >= (hasStarted ? answers : 35))
        {
            return null;
        }
        var going = 60 + (Roll("comes", playerId, Guid.Empty) % 30);
        var roll = Roll("status", eventId, playerId);
        return roll < going ? RsvpStatus.Going : roll % 2 == 0 ? RsvpStatus.NotGoing : RsvpStatus.Maybe;
    }

    /// <summary>How long before the event the player answered: 2 to 49 hours.</summary>
    public static TimeSpan AnswerLeadTime(Guid eventId, Guid playerId) => TimeSpan.FromHours(2 + (Roll("lead", eventId, playerId) % 48));

    private static Slot At(DayOfWeek day, int court, CourtArea area, int hour, int minute, int minutes, int? team) =>
        new(day, court, area, new TimeOnly(hour, minute), minutes, team);

    private static Guid RowId(string kind, DateOnly date, Slot slot)
    {
        var bytes = Hash(string.Create(CultureInfo.InvariantCulture, $"courtside-demo|{kind}|{date:yyyy-MM-dd}|{slot.Key}"))[..16];
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x80); // RFC 9562 version 8: an id built by the application
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }

    /// <summary>A stable number from 0 to 99.</summary>
    private static int Roll(string purpose, Guid a, Guid b) =>
        (int)(BinaryPrimitives.ReadUInt32BigEndian(Hash($"{purpose}|{a:N}|{b:N}")) % 100);

    private static byte[] Hash(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));
}
