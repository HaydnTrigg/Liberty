using System;

namespace Liberty.Rendering.Characters;

[Flags]
public enum DeformPartFlags : uint
{
    None = 0,

    SkipHighLods = 0x0001,

    SkipFirstLod = 0x0002,
}
