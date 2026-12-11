using System;
using Liberty.Engine.Components;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

public static class FxRandom
{
    private static uint state;
    private static uint sequence;

    public static float Next()
    {
        uint mixed = (((state & 0xFF) << 8) ^ (state & 0xFF00)) | ((state ^ sequence) & 0xFF);
        uint feedback = ((state >> 14) & 1) ^ (state & 1);
        state = feedback + mixed * 2;
        sequence++;
        return (((state >> 8) & 0xFF) ^ (state & 0xFF)) * 0.0039215689f;
    }

    public static void Reset()
    {
        state = 0;
        sequence = 0;
    }
}

internal static class FxMath
{
    public static uint Crc(string? text) => text == null ? 0 : DacomCrc.ComputeCaseSensitive(text);

    public static (float Cosine, float Sine) SinCos(float angle)
    {
        uint angleSign = BitConverter.SingleToUInt32Bits(angle) & 0x80000000;
        float quarters = Math.Abs(angle) * 0.63661975f;
        float cosQuarters = quarters + 1.0f;
        int cosTurns = FloatConversion.DoubleToInt(cosQuarters);
        int sinTurns = FloatConversion.DoubleToInt(quarters);

        uint cosSign = ((uint)cosTurns << 30) & 0x80000000;
        uint sinSign = (((uint)sinTurns << 30) & 0x80000000) ^ angleSign;

        float cosFraction = cosQuarters - cosTurns;
        if ((cosTurns & 1) != 0)
        {
            cosFraction = 1.0f - cosFraction;
        }
        float sinFraction = quarters - sinTurns;
        if ((sinTurns & 1) != 0)
        {
            sinFraction = 1.0f - sinFraction;
        }
        return (QuarterTurnSine(cosFraction, cosSign), QuarterTurnSine(sinFraction, sinSign));
    }

    private static float QuarterTurnSine(float x, uint sign)
    {
        float x2 = x * x;
        float p = ((x2 * -0.0046817539f + 0.079692625f) * x2 + -0.64596409f) * x2 + 1.5707964f;
        return p * BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(x) | sign);
    }

    public static void FastNormalize(ref Vector v) => v = v * FastMath.InverseSquareRoot(v.MagnitudeSquared());

    public static Vector RandomDirection()
    {
        float y = (FxRandom.Next() - 0.5f) * 2.0f;
        float x = (FxRandom.Next() - 0.5f) * 2.0f;
        float z = (FxRandom.Next() - 0.5f) * 2.0f;
        Vector direction = new(x, y, z);
        FastNormalize(ref direction);
        return direction;
    }

    public static Vector ConeDirection(float minAngle, float angleRange)
    {
        float azimuth = FxRandom.Next() * (2.0f * MathConstants.Pi);
        float polar = FxRandom.Next() * angleRange + minAngle;
        double sinPolar = Math.Sin(polar);
        return new Vector((float)(Math.Cos(azimuth) * sinPolar), (float)Math.Cos(polar), (float)-(Math.Sin(azimuth) * sinPolar));
    }

    public static void GrowSphere(ref FxSphere sphere, in FxSphere other)
    {
        Vector offset = other.Center - sphere.Center;
        float distance = FastMath.Length(offset);
        if (distance + sphere.Radius < other.Radius)
        {
            sphere = other;
        }
        else if (!(other.Radius + distance < sphere.Radius))
        {
            float radius = (other.Radius + sphere.Radius + distance) * 0.5f;
            if (!(distance <= 0.000001f))
            {
                offset = offset / distance;
                sphere.Center = sphere.Center + offset * (radius - sphere.Radius);
            }
            sphere.Radius = radius;
        }
    }

    public static int FrameNumber(uint frameCount, float position) => CNumbers.LegacyFtol((float)(frameCount - 1) * position);

    public static uint AlphaBits(float alpha) => (uint)CNumbers.LegacyFtol(alpha * 255.0f) << 24;
}
