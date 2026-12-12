namespace Liberty.Game.Common;

[global::System.Flags]
public enum VisitFlags : byte
{
    None = 0,

    Seen = 0x01,

    Infocard = 0x02,

    Commodities = 0x04,

    Equipment = 0x08,

    Ships = 0x10,

    Zone = 0x20,

    Faction = 0x40,

    Never = 0x80,

    ZoneMineable = 0x04,

    ZoneDescribed = 0x08,

    Wreck = 0x10,

    WreckLooted = 0x08,
}
