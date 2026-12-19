using System.Numerics;

namespace Liberty.Audio;

public struct SoundSourceState
{
    public AudioSource Source;

    public SoundArchetype? Archetype;
    public bool IsOn;
    public bool Is3D;
    public bool IsLooping;

    public uint StartTime;

    public float Attenuation;

    public float Pitch;

    public float Pan;

    public Vector3 Position;
    public float MinDistance;
    public float MaxDistance;
    public SoundCone Cone;
    public Vector3 Velocity;
}
