using System;

namespace Liberty.Rendering.Alchemy;

[Flags]
internal enum FxAppearanceFlags : uint
{
    None = 0,

    TriangleTexture = 0x0001,

    QuadTexture = 0x0002,

    MotionBlur = 0x0004,

    UseCommonTextureFrame = 0x0008,

    FlipTextureU = 0x1000,

    FlipTextureV = 0x2000,

    CenterOnPosition = 0x0001,

    ViewingAngleFade = 0x0010,

    DuplicateFirstParticle = 0x0100,

    DisablePlaceHolder = 0x0200,

    LineAppearance = 0x0400,
}
