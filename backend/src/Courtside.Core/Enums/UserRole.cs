namespace Courtside.Core.Enums;

/// <summary>Stored as smallint. Explicit values so reordering the enum never changes stored data.</summary>
public enum UserRole : short
{
    Admin = 1,
    Coach = 2,
    Player = 3,
}
