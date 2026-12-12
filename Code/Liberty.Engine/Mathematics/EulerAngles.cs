using System;

namespace Liberty.Engine.Mathematics;

public static class EulerAngles
{
    private const float FloatEpsilon = 1.192092896e-07f;

    public static void FromMatrix(out float xAngle, out float yAngle, out float zAngle, in Matrix3 rotation, bool negate)
    {
        Vector iAxis = rotation.GetI();
        Vector jAxis = rotation.GetJ();
        Vector kAxis = rotation.GetK();

        float cosineY = (float)Math.Sqrt(iAxis.X * iAxis.X + iAxis.Y * iAxis.Y);
        bool iAxisNotAlongZ = cosineY > 16 * FloatEpsilon;
        if (iAxisNotAlongZ)
        {
            if (negate)
            {
                xAngle = (float)Math.Atan2(jAxis.Z, -kAxis.Z);
                yAngle = (float)Math.Atan2(-iAxis.Z, -cosineY);
                zAngle = (float)Math.Atan2(iAxis.Y, -iAxis.X);
            }
            else
            {
                xAngle = (float)Math.Atan2(jAxis.Z, kAxis.Z);
                yAngle = (float)Math.Atan2(-iAxis.Z, cosineY);
                zAngle = (float)Math.Atan2(iAxis.Y, iAxis.X);
            }
        }
        else
        {
            if (negate)
            {
                xAngle = (float)Math.Atan2(kAxis.Y, -jAxis.Y);
                yAngle = (float)Math.Atan2(iAxis.Z, -cosineY);
            }
            else
            {
                xAngle = (float)Math.Atan2(-kAxis.Y, jAxis.Y);
                yAngle = (float)Math.Atan2(-iAxis.Z, cosineY);
            }
            zAngle = 0;
        }
    }
}
