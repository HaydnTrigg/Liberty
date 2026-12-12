using System;

namespace Liberty.Audio;

[Flags]
public enum ArchetypeOptions : uint
{
    MuteAtMaxDistance = 1,
    FrequencyControl = 2,
    ThreeD = 8,
    Pan = 0x10,
    LoopRegion = 0x40,
}
