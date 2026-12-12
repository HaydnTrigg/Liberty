using System;

namespace Liberty.Engine.Scene.Animation;

[Flags]
public enum AnimationFlags : uint
{
    Forward = 0x00,

    Backwards = 0x01,

    Loop = 0x02,

    Oscillate = 0x04,

    TranslationBlendX = 0x08,

    TranslationBlendY = 0x10,

    TranslationBlendZ = 0x20,

    NoTranslationOffset = 0x40,

    Overlay = 0x80,
}
