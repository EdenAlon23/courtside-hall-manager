namespace Courtside.Core.Enums;

/// <summary>Who agreed to SMS/WhatsApp for a player: the player, or a parent/guardian (expected for minors).</summary>
public enum ConsentGivenBy : short
{
    Player = 0,
    Guardian = 1,
}
