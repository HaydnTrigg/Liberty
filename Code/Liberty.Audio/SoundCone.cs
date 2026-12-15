using System.Numerics;

namespace Liberty.Audio;

public readonly record struct SoundCone(uint Inside, uint Outside, Vector3 Orientation, float OutsideAttenuation);
