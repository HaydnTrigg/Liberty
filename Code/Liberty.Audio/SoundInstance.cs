using System;
using System.Numerics;

namespace Liberty.Audio;

internal sealed class SoundInstance : IDisposable
{
    public SoundInstance(nuint id, SoundArchetype archetype, int archetypeIndex, Voice voice)
    {
        Id = id;
        Archetype = archetype;
        SourceArchetype = archetypeIndex;
        Voice = voice;
        Is3D = archetype.Is3D;
        HasFrequencyControl = archetype.HasFrequencyControl;
    }

    public nuint Id { get; }

    public SoundArchetype Archetype { get; }

    public int SourceArchetype { get; set; }

    public Voice Voice { get; }

    public int SubmittedIndex { get; set; }

    public bool Playing { get; set; }

    public bool HasFrequencyControl { get; }

    public float CachedDistanceSquared;
    public float CachedMax;
    public float CachedMaxSquared;
    public float CachedMin;
    public float CachedMinSquared;
    public Vector3 CachedPosition;
    public Vector3 CachedSoundPan;

    public bool Is3D;

    public uint StartTime;

    public float FrequencyRatio = 1.0f;
    public int Volume;
    public int Pan;
    public bool HeadRelative;
    public uint ConeInsideAngle = 360;
    public uint ConeOutsideAngle = 360;
    public Vector3 ConeOrientation = Vector3.UnitZ;
    public int ConeOutsideVolume;
    public Vector3 Velocity;

    public float ReverbMix = -1.0f;

    public void Dispose() => Voice.Dispose();
}
