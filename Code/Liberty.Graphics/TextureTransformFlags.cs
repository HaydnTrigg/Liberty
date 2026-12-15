using System;

namespace Liberty.Graphics;

[Flags]
public enum TextureTransformFlags : uint
{
    Disable = 0,
    Count1 = 1,
    Count2 = 2,
    Count3 = 3,
    Count4 = 4,
    Projected = 256,
}
