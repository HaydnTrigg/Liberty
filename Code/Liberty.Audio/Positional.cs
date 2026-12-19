using System;
using System.Numerics;

namespace Liberty.Audio;

public static class Positional
{
    internal const float ThreeDLevel = 0.57735027f;

    internal const float SpeedOfSound = 359.0f;

    internal const float SilentDecibels = -100.0f;

    public const float MaxPanDecibels = 100.0f;

    internal const float MaxDopplerFactor = 10.0f;

    internal const float MaxRolloffFactor = 10.0f;

    internal static float DecibelsToAmplitude(float decibels)
    {
        if (decibels <= SilentDecibels)
        {
            return 0.0f;
        }
        if (decibels >= 0.0f)
        {
            return 1.0f;
        }
        return MathF.Pow(10.0f, decibels / 20.0f);
    }

    internal static void Orthonormalize(ref Vector3 front, ref Vector3 top)
    {
        float length = MathF.Sqrt(Vector3.Dot(front, front));
        front = length < 1e-6f ? Vector3.UnitZ : front * (1.0f / length);

        Vector3 perpendicular = top - front * Vector3.Dot(top, front);
        length = MathF.Sqrt(Vector3.Dot(perpendicular, perpendicular));
        if (length < 1e-6f)
        {
            perpendicular = MathF.Abs(front.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
            perpendicular -= front * Vector3.Dot(perpendicular, front);
            length = MathF.Sqrt(Vector3.Dot(perpendicular, perpendicular));
        }
        top = perpendicular * (1.0f / length);
    }

    internal static float DistanceGain(float distance, in SoundEmitter emitter, float rolloff)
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

    internal static float ConeGain(Vector3 offset, float distance, in SoundEmitter emitter)
    {
        uint outsideAngle = Math.Min(emitter.ConeOutsideAngle, SoundCone.FullAngle);
        uint insideAngle = Math.Min(emitter.ConeInsideAngle, outsideAngle);
        Vector3 orientation = emitter.ConeOrientation;
        float length = MathF.Sqrt(Vector3.Dot(orientation, orientation));
        if (insideAngle == SoundCone.FullAngle || length <= 0.0f || distance <= 0.0f)
        {
            return 1.0f;
        }

        float toListenerCosine = -Vector3.Dot(orientation, offset) / (length * distance);
        const float RadiansPerDegree = float.Pi / 180.0f;
        float insideCosine = MathF.Cos(0.5f * insideAngle * RadiansPerDegree);
        float outsideCosine = MathF.Cos(0.5f * outsideAngle * RadiansPerDegree);
        if (toListenerCosine >= insideCosine)
        {
            return 1.0f;
        }
        if (toListenerCosine <= outsideCosine || insideCosine <= outsideCosine)
        {
            return DecibelsToAmplitude(emitter.ConeOutsideVolume);
        }
        float fraction = (insideCosine - toListenerCosine) / (insideCosine - outsideCosine);
        return DecibelsToAmplitude(fraction * emitter.ConeOutsideVolume);
    }

    internal static (float Left, float Right) StereoGains(float side)
    {
        float nearPower = MathF.Pow(2.0f, MathF.Asin(MathF.Abs(side)) / (0.5f * float.Pi) - 1.0f);
        float nearGain = MathF.Sqrt(Math.Clamp(nearPower, 0.0f, 1.0f));
        float farGain = MathF.Sqrt(Math.Clamp(1.0f - nearPower, 0.0f, 1.0f));
        return side < 0.0f ? (nearGain, farGain) : (farGain, nearGain);
    }
}
