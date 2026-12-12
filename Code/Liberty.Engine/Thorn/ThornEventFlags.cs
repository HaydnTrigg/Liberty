using System;

namespace Liberty.Engine.Thorn;

[Flags]
public enum ThornEventFlags : uint
{
    None = 0,

    UseScriptDuration = 0x01,

    LoopMotion = 0x02,

    UpdatePosition = 0x02,

    UpdateOrientation = 0x04,

    LookAtEntity = 0x08,

    QuaternionOrientation = 0x10,

    EntityRelative = 0x20,

    ParentChild = 0x40,

    OrientationRelative = 0x80,

    Sound3D = 0x02,

    StreamSound = 0x04,

    LoopSound = 0x08,
}
