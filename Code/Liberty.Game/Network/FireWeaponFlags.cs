using System;

namespace Liberty.Game.Network;

[Flags]
internal enum FireWeaponFlags : byte
{
    XByte = 0x01,
    XShort = 0x02,
    YByte = 0x04,
    YShort = 0x08,
    ZByte = 0x10,
    ZShort = 0x20,
    OneHardpoint = 0x40,
}
