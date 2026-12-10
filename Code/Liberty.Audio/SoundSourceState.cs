using System;
using System.Numerics;

namespace Liberty.Audio;

[Flags]
public enum SourceFlags : uint
{
    None = 0,
    On = 1,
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

public struct SoundSourceState
{
    public nuint Id;

    public int Archetype;
    public SourceFlags Flags;

    public uint StartTime;

    public float Attenuation;

    public float Frequency;

    public int Pan;

    public Vector3 Position;
    public float MinDistance;
    public float MaxDistance;

    public uint ConeInside;

    public uint ConeOutside;

    public Vector3 ConeOrientation;

    public float ConeOutsideAttenuation;

    public Vector3 Velocity;
    public float ReverbMix;

    public int SoundMode;

    public int ApplyMode;

    public readonly bool Has(SourceFlags flag) => (Flags & flag) != 0;
}
