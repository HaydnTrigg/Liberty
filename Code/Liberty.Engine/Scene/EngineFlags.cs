using System;

namespace Liberty.Engine.Scene;

[Flags]
public enum EngineFlags : uint
{
    None = 0,

    DontRecurse = 1,

    UpdateComponents = 2,

    UpdateWithoutAncestors = 8,
}
