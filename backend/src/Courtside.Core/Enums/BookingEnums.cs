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
