using System;

namespace Liberty.Rendering.Characters;

[Flags]
public enum AimFlags : uint
{
    None = 0,

    Point = 0x01,

    AimI = 0x04,

    AimJ = 0x08,

    AimK = 0x10,

    EndEffectorPosition = 0x20,

    EndEffectorOrientation = 0x40,

    IgnoreLimits = 0x80,

    Overlay = 0x100,
}
