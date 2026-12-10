using System;

namespace Liberty.Engine.Mathematics;

public static class FastMath
{
    public static float InverseSquareRoot(float x)
    {
        int bits = 0x5F3759DF - (BitConverter.SingleToInt32Bits(x) >> 1);
        float y = BitConverter.Int32BitsToSingle(bits);
        return (1.5f - y * y * x * 0.5f) * y;
    }

    public static float Length(in Vector v)
    {
        float squared = v.MagnitudeSquared();
        return squared * InverseSquareRoot(squared);
    }
}
