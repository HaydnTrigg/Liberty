using System.Numerics;

namespace Liberty.Audio;

internal struct SoundEmitter
{
    public Vector3 Position;

    public Vector3 Velocity;

    public float MinDistance;
    public float MaxDistance;
    public bool MuteAtMaxDistance;
    public bool HeadRelative;

    public uint ConeInsideAngle;

    public uint ConeOutsideAngle;

    public Vector3 ConeOrientation;

    public int ConeOutsideVolume;
}
