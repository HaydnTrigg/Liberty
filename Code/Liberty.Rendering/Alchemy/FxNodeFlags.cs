using System;

namespace Liberty.Rendering.Alchemy;

[Flags]
public enum FxNodeFlags : uint
{
    Expired = 0x00000001,

    LocalSet = 0x00000004,

    WorldSet = 0x00000008,

    Detached = 0x80000000,
}
