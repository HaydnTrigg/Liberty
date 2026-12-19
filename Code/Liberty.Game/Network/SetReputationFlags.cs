using System;

namespace Liberty.Game.Network;

[Flags]
internal enum SetReputationFlags : byte
{
    Affiliation = 0x01,
}
