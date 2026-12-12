using System;

namespace Liberty.Rendering.Materials;

[Flags]
public enum MaterialRenderFlags : uint
{
    None = 0,

    DontClip = 0x0002,

    PersistentVertices = 0x0004,

    PersistentIndices = 0x0008,

    HasDepth = 0x0020,

    Sorted = 0x0040,

    NoVertexBuffer = 0x0080,

    Prebound = 0x0100,

    KeepTransforms = 0x0200,

    NoAlphaTest = 0x0400,
}
