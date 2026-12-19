using System;

namespace Liberty.Game.Common;

[Flags]
public enum EquipType : uint
{
    None = 0,
    Light = 0x00000001,
    AttachedFx = 0x00000002,
    MineDropper = 0x00000020,
    CountermeasureDropper = 0x00000040,
    Gun = 0x00000080,
    Shield = 0x00000100,
    ShieldGenerator = 0x00000200,
    Thruster = 0x00000400,
    CargoPod = 0x00000800,
    CloakingDevice = 0x00001000,
    Cargo = 0x00010000,
    Engine = 0x00020000,
    Power = 0x00040000,
    Scanner = 0x00080000,
    Tractor = 0x00100000,
    RepairDroid = 0x00200000,
    InternalFx = 0x00400000,
    TradeLaneEquip = 0x00800000,
    Armor = 0x01000000,
    Launchers = 0x000000E0,
    Attached = 0x00001FE0,
    External = 0x00001FE3,
    Internal = 0x01FF0000,
    Passive = 0x00C10003,
    All = 0xFFFFFFFF,
}
