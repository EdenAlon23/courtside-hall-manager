namespace Courtside.Core.Enums;

/// <summary>Stored as smallint. The overlap exclusion constraint ignores <see cref="Cancelled"/> (value 3), so keep the numbers stable.</summary>
public enum BookingStatus : short
{
    Pending = 1,
    Confirmed = 2,
    Cancelled = 3,
    Completed = 4,
}

public enum PaymentMethod : short
{
    Cash = 1,
    Transfer = 2,
    Bit = 3,
    Card = 4,
}

/// <summary>
/// Which part of a court a booking takes. A full court is both halves, so it clashes with either half;
/// the two halves do not clash with each other (two teams can practise side by side).
/// In the database the area is a unit range on a 2-unit court: Full = [0,2), HalfA = [0,1), HalfB = [1,2),
/// which lets the GiST exclusion constraint use the range overlap operator.
/// </summary>
public enum CourtArea : short
{
    Full = 0,
    HalfA = 1,
    HalfB = 2,
}

public static class CourtAreas
{
    public static bool Overlap(CourtArea a, CourtArea b) => a == CourtArea.Full || b == CourtArea.Full || a == b;

    public static bool IsHalf(this CourtArea area) => area != CourtArea.Full;

    /// <summary>Share of the full-court price: a half costs half.</summary>
    public static decimal PriceShare(this CourtArea area) => area == CourtArea.Full ? 1m : 0.5m;

    public static CourtArea Other(this CourtArea half) => half switch
    {
        CourtArea.HalfA => CourtArea.HalfB,
        CourtArea.HalfB => CourtArea.HalfA,
        _ => CourtArea.Full,
    };
}
