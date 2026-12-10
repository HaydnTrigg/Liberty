using System.Numerics;

namespace Liberty.Audio;

internal struct SoundListener
{
    public Vector3 Front;

    public Vector3 Top;

    public Vector3 Position;

    public Vector3 Velocity;

    public float DistanceFactor;

    public float DopplerFactor;

    public float RolloffFactor;
}
