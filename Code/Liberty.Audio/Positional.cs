using System;
using System.Numerics;

namespace Liberty.Audio;

internal static class Positional
{
    public const float ThreeDLevel = 0.57735027f;

    public const float SpeedOfSound = 359.0f;

    public const int SilentCentibels = -10000;

    public static float CentibelsToAmplitude(int centibels)
    {
        if (centibels <= SilentCentibels)
        {
            return 0.0f;
        }
        if (centibels >= 0)
        {
            return 1.0f;
        }
        return MathF.Pow(10.0f, centibels / 2000.0f);
    }

    public static void Orthonormalize(ref Vector3 front, ref Vector3 top)
    {
        float length = MathF.Sqrt(Vector3.Dot(front, front));
        front = length < 1e-6f ? Vector3.UnitZ : front * (1.0f / length);

        Vector3 up = top - front * Vector3.Dot(top, front);
        length = MathF.Sqrt(Vector3.Dot(up, up));
        if (length < 1e-6f)
        {
            up = MathF.Abs(front.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
            up -= front * Vector3.Dot(up, front);
            length = MathF.Sqrt(Vector3.Dot(up, up));
        }
        top = up * (1.0f / length);
    }

    public static float DistanceGain(float distance, in SoundEmitter emitter, float rolloff)
    {
        if (emitter.MuteAtMaxDistance && distance > emitter.MaxDistance)
        {
            return 0.0f;
        }
        if (distance > emitter.MaxDistance)
        {
            distance = emitter.MaxDistance;
        }
        if (distance <= emitter.MinDistance || rolloff <= 0.0f)
        {
            return 1.0f;
        }
        return emitter.MinDistance / (emitter.MinDistance + rolloff * (distance - emitter.MinDistance));
    }

    public static float ConeGain(Vector3 offset, float distance, in SoundEmitter emitter)
    {
        uint outsideAngle = Math.Min(emitter.ConeOutsideAngle, 360u);
        uint insideAngle = Math.Min(emitter.ConeInsideAngle, outsideAngle);
        Vector3 orientation = emitter.ConeOrientation;
        float length = MathF.Sqrt(Vector3.Dot(orientation, orientation));
        if (insideAngle == 360 || length <= 0.0f || distance <= 0.0f)
        {
            return 1.0f;
        }

        float toListener = -Vector3.Dot(orientation, offset) / (length * distance);
        const float degrees = Interop.X3DAudio.Pi / 180.0f;
        float insideCos = MathF.Cos(0.5f * insideAngle * degrees);
        float outsideCos = MathF.Cos(0.5f * outsideAngle * degrees);
        if (toListener >= insideCos)
        {
            return 1.0f;
        }
        if (toListener <= outsideCos || insideCos <= outsideCos)
        {
            return CentibelsToAmplitude(emitter.ConeOutsideVolume);
        }
        float fraction = (insideCos - toListener) / (insideCos - outsideCos);
        return CentibelsToAmplitude((int)(fraction * emitter.ConeOutsideVolume));
    }

    public static (float Left, float Right) StereoGains(float side)
    {
        float nearPower = MathF.Pow(2.0f, MathF.Asin(MathF.Abs(side)) / (0.5f * Interop.X3DAudio.Pi) - 1.0f);
        float nearGain = MathF.Sqrt(Math.Clamp(nearPower, 0.0f, 1.0f));
        float farGain = MathF.Sqrt(Math.Clamp(1.0f - nearPower, 0.0f, 1.0f));
        return side < 0.0f ? (nearGain, farGain) : (farGain, nearGain);
    }
}
