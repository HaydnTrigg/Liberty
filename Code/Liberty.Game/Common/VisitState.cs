using System;

namespace Liberty.Game.Common;

[Flags]
public enum VisitState : byte
{
    None = 0,

    Seen = 0x01,

    Infocard = 0x02,

    Commodities = 0x04,

    ZoneMineable = Commodities,

    Equipment = 0x08,

    ZoneDescribed = Equipment,

    WreckLooted = Equipment,

    Ships = 0x10,

    Wreck = Ships,

    Zone = 0x20,

    Faction = 0x40,

    Never = 0x80,
}
