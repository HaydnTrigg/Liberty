using System.Numerics;

namespace Liberty.Audio;

public readonly record struct SoundCone(uint Inside, uint Outside, Vector3 Orientation, float OutsideAttenuation)
{
    public const uint FullAngle = 360;

    public static readonly SoundCone Open = new(FullAngle, FullAngle, Vector3.UnitZ, 0.0f);
}
