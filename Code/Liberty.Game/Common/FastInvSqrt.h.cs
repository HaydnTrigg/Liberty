
namespace Liberty.Game.Common;

public static partial class Globals
{
    public static float fast_inv_sqrt(float x)
    {
        int i;
        float y;

        i = global::System.BitConverter.SingleToInt32Bits(x);
        i = 0x5F3759DF - (i >> 1);
        y = global::System.BitConverter.Int32BitsToSingle(i);

        return (1.5f - y * y * x * 0.5f) * y;
    }

    public static float fast_length(in Vector v)
    {
        float squared = v.MagnitudeSquared();
        return squared * fast_inv_sqrt(squared);
    }
}
