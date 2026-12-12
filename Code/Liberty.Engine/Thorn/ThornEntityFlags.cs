using System;

namespace Liberty.Engine.Thorn;

[Flags]
public enum ThornEntityFlags : uint
{
    None = 0,

    EntityReference = 0x01,

    LitAmbient = 0x02,

    LitDynamic = 0x04,

    EntityHidden = 0x10,

    FogPropertiesRemoved = 0x20,

    Sound3D = 0x02,

    StreamSound = 0x04,

    LoopSound = 0x08,
}
