using System;

namespace Liberty.Rendering.Alchemy;

[Flags]
public enum FxNodeKinds : uint
{
    Emitter = 1,

    Field = 2,

    Appearance = 4,

    All = 7,
}
