using System;

namespace Liberty.Engine.Thorn;

[Flags]
public enum ThornIKFlags : uint
{
    None = 0,

    AimsAtPoint = 0x01,

    AimsI = 0x04,

    AimsJ = 0x08,

    AimsK = 0x10,

    PlacesEndEffector = 0x20,

    OrientsEndEffector = 0x40,

    IgnoresLimits = 0x80,

    Overlays = 0x100,
}
