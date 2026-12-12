using System;

namespace Liberty.Rendering.Materials;

[Flags]
public enum MaterialFlags : uint
{
    None = 0,

    TwoSided = 0x01,

    Translucent = 0x02,

    OpacityPass = 0x08,

    Batched = 0x10,

    ApplyPerPrimitive = 0x20,
}
