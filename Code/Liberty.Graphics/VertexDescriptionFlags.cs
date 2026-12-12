using System;

namespace Liberty.Graphics;

[Flags]
public enum VertexDescriptionFlags : uint
{
    None = 0,

    ArrayOfStructures = 1 << 1,

    Indexed = 1 << 2,
}
