namespace Liberty.Game.Network;

[global::System.Flags]
internal enum CreateShipFlags : byte
{
    UsingTradelane = 0x01,
    Flagged = 0x02,
    Player = 0x04,
}
