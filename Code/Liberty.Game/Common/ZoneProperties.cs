namespace Liberty.Game.Common;

[global::System.Flags]
public enum ZoneProperties : uint
{
    None = 0,
    ObjectDensityLow = 0x1,
    ObjectDensityMedium = 0x2,
    ObjectDensityHigh = 0x4,
    DangerDensityLow = 0x8,
    DangerDensityMedium = 0x10,
    DangerDensityHigh = 0x20,
    Rock = 0x40,
    Debris = 0x80,
    Ice = 0x100,
    Lava = 0x200,

    Nomad = 0x400,
    Crystal = 0x800,
    Mines = 0x1000,

    Badlands = 0x2000,
    VolatileGases = 0x4000,
    Nebula = 0x8000,

    Damage = 0x40000,

    Drag = 0x80000,

    Interference = 0x100000,

    Spacedust = 0x200000,

    Music = 0x400000,

    Density = 0x7FC0,

    Fog = 0x18000,

    Exclusion = 0x30000,

    Fields = 0x3FFC0,
}
