using System;

namespace Liberty.Audio;

[Flags]
public enum DeviceOptions : uint
{
    None = 0,
    Use2DHardware = 1,
    Use3DHardware = 2,
    UseEax = 4,
    UseA3D = 8,
    RightHanded = 16,
    CreateAll2DInSoftware = 32,
    Software3DUserDefined = 64,
    Software3DBasic = 128,
    Software3DLight = 256,
    Software3DFull = 512,
    Software3DNone = 1024,
    NoHardware = 2048,
}

[Flags]
public enum ArchetypeOptions : uint
{
    None = 0,
    MuteAtMaxDistance = 1,
    FrequencyControl = 2,
    StickyFocus = 4,
    ThreeD = 8,
    Pan = 0x10,
    Software = 0x20,
    LoopRegion = 0x40,
}

public enum SoftwareAlgorithm
{
    User = 0,
    Basic = 1,
    Light = 2,
    Full = 3,

    None = 4,
}

public sealed record SoundManagerOptions
{
    public DeviceOptions RequestedOptions { get; init; }
    public SoftwareAlgorithm Algorithm { get; init; }

    public uint MaxChannels { get; init; }

    public bool ForceFrequencyControlToSoftware { get; init; }

    public bool NeverSetStartPosition { get; init; }

    public bool ExtraDebugInfo { get; init; }

    public float MaxPan { get; init; } = 10000;

    public uint ReverbEnvironment { get; init; }
    public float ReverbVolume { get; init; }
    public float ReverbDecay { get; init; } = 0.1f;
    public float ReverbDamping { get; init; } = 1.0f;
}
