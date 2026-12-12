using System;

namespace Liberty.Rendering.Meshes;

[Flags]
public enum RenderFlags : uint
{
    None = 0,

    RelativeLod = 0x0008,

    TranslateFirst = 0x0010,

    TransformLocal = 0x0020,

    LocalScale = TranslateFirst | TransformLocal,

    DontRecurseTransform = 0x0040,

    SameLod = 0x0080,

    DontCullFrustum = 0x0100,

    DontCullFaces = 0x0200,

    DontClip = 0x1000,

    DontRenderChildren = 0x2000,

    DontSort = 0x4000,

    NoVertexBuffer = 0x8000,
}
