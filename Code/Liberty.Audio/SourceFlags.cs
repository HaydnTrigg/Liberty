using System;

namespace Liberty.Audio;

[Flags]
public enum SourceFlags : uint
{
    IsOn = 1,
    ThreeD = 2,
    Looping = 4,
    HasFrequency = 8,
    HasPan = 16,
    HasCone = 32,
    HasVelocity = 64,
    HasReverbMix = 128,
    HasSoundMode = 256,
    HasApplyMode = 512,
    HasPosition = 1024,
    HasMaxDistance = 2048,
}
