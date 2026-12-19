using System;

namespace Liberty.Game.Content;

[Flags]
public enum VoiceFlags : uint
{
    None = 0,
    Male = 0x1,
    Female = 0x2,
    CombatLevel2 = 0x4,
    Scan = 0x8,
    HailHailee = 0x10,
    HailDock = 0x20,
    DockRequestDock = 0x40,
    DockRequestDocker = 0x80,
    Behavior = 0x100,
    MiscChatter = 0x200,
    Fidget = 0x400,
    CombatDock = 0x800,
    RandomMissionShip = 0x1000,
    MissionCommission = 0x2000,
    CombatLevel1 = 0x4000,
    CombatLevel3 = 0xC004,
}
