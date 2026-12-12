using System;

namespace Liberty.Engine.Mathematics;

public static class FastMath
{
    public static float InverseSquareRoot(float value)
    {
        int bits = 0x5F3759DF - (BitConverter.SingleToInt32Bits(value) >> 1);
        float estimate = BitConverter.Int32BitsToSingle(bits);
        return (1.5f - estimate * estimate * value * 0.5f) * estimate;
    }

    public static float Length(in Vector vector)
    {
        float squared = vector.MagnitudeSquared();
        return squared * InverseSquareRoot(squared);
    }
}
