using System;

namespace Liberty.Engine.Mathematics;

public static class EulerAngles
{
    private const float FloatEpsilon = 1.192092896e-07f;

    public static void FromMatrix(out float x, out float y, out float z, in Matrix3 r, bool negate)
    {
        Vector i = r.GetI();
        Vector j = r.GetJ();
        Vector k = r.GetK();

        float cy = (float)Math.Sqrt(i.X * i.X + i.Y * i.Y);

        if (cy > 16 * FloatEpsilon)
        {
            if (negate)
            {
                x = (float)Math.Atan2(j.Z, -k.Z);
                y = (float)Math.Atan2(-i.Z, -cy);
                z = (float)Math.Atan2(i.Y, -i.X);
            }
            else
            {
                x = (float)Math.Atan2(j.Z, k.Z);
                y = (float)Math.Atan2(-i.Z, cy);
                z = (float)Math.Atan2(i.Y, i.X);
            }
        }
        else
        {
            if (negate)
            {
                x = (float)Math.Atan2(k.Y, -j.Y);
                y = (float)Math.Atan2(i.Z, -cy);
            }
            else
            {
                x = (float)Math.Atan2(-k.Y, j.Y);
                y = (float)Math.Atan2(-i.Z, cy);
            }
            z = 0;
        }
    }
}
