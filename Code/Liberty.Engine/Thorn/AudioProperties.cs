using System;

namespace Liberty.Engine.Thorn;

[Flags]
public enum AudioProperties : uint
{
    None = 0,

    Attenuation = 1 << 0,

    Pan = 1 << 1,

    MinimumDistance = 1 << 2,

    MaximumDistance = 1 << 3,

    InsideConeAngle = 1 << 4,

    OutsideConeAngle = 1 << 5,

    OutsideConeAttenuation = 1 << 6,

    ReverbMix = 1 << 7,

    All = 0xFFFFFFFF,
}
