using System;

namespace Liberty.Game.Network;

[Flags]
internal enum CreateShipFlags : byte
{
    UsingTradelane = 0x01,
    Flagged = 0x02,
    Player = 0x04,
}
