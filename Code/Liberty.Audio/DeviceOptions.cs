using System;

namespace Liberty.Audio;

[Flags]
public enum DeviceOptions : uint
{
    Use2DHardware = 1,
    Use3DHardware = 2,
    UseEax = 4,
    RightHanded = 16,
    CreateAll2DInSoftware = 32,
    Software3DUserDefined = 64,
    Software3DBasic = 128,
    Software3DLight = 256,
    Software3DFull = 512,
}
