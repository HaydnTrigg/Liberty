namespace Liberty.Game.Common;

public static class OrientationMatrices
{
    public static Matrix3 Look(in Vector direction)
    {
        Vector zAxis;
        float length = direction.Magnitude();
        if (length > 0.0001)
        {
            zAxis = direction * (float)(-1.0 / length);
        }
        else
        {
            zAxis = new Vector(1.0f, 0.0f, 0.0f);
        }

        Vector side;
        if (global::System.Math.Abs((double)zAxis.X) < 0.0001 && global::System.Math.Abs((double)zAxis.Y) < 0.0001)
        {
            side = new Vector(1.0f, 0.0f, 0.0f);
        }
        else
        {
            side = new Vector(zAxis.Y, -zAxis.X, 0.0f);
        }

        Vector yAxis = Vector.Cross(zAxis, side);
        yAxis.Normalize();
        Vector xAxis = Vector.Cross(yAxis, zAxis);
        return new Matrix3(xAxis.X, yAxis.X, zAxis.X, xAxis.Y, yAxis.Y, zAxis.Y, xAxis.Z, yAxis.Z, zAxis.Z);
    }

    public static Matrix3 LookYUp(in Vector direction)
    {
        Vector zAxis;
        float lengthSquared = direction.MagnitudeSquared();
        if (lengthSquared > 0.0001)
        {
            zAxis = direction * (float)(-1.0 / global::System.Math.Sqrt(lengthSquared));
        }
        else
        {
            zAxis = new Vector(0.0f, 0.0f, -1.0f);
        }

        Vector side;
        if (global::System.Math.Abs((double)zAxis.X) < 0.0001 && global::System.Math.Abs((double)zAxis.Z) < 0.0001)
        {
            side = new Vector(1.0f, 0.0f, 0.0f);
        }
        else
        {
            side = new Vector(zAxis.Z, 0.0f, -zAxis.X);
        }

        Vector yAxis = Vector.Cross(zAxis, side);
        yAxis.Normalize();
        Vector xAxis = Vector.Cross(yAxis, zAxis);
        return new Matrix3(xAxis.X, yAxis.X, zAxis.X, xAxis.Y, yAxis.Y, zAxis.Y, xAxis.Z, yAxis.Z, zAxis.Z);
    }

    public static Matrix3 LookAt(in Transform transform, in Vector target)
    {
        Matrix3 orientation = transform.Orientation;
        Vector zAxis = transform.Translation - target;
        if (zAxis.X == 0.0f && zAxis.Y == 0.0f && zAxis.Z == 0.0f)
        {
            return orientation;
        }

        zAxis *= (float)(1.0 / zAxis.Magnitude());

        Vector xAxis;
        Vector yAxis;
        if (global::System.Math.Abs((double)Vector.Dot(orientation.GetJ(), zAxis)) > 0.98)
        {
            yAxis = orientation.GetI();
            xAxis = yAxis - zAxis * Vector.Dot(yAxis, zAxis);
            xAxis.Normalize();
            yAxis = Vector.Cross(zAxis, xAxis);
        }
        else
        {
            xAxis = orientation.GetJ();
            yAxis = xAxis - zAxis * Vector.Dot(xAxis, zAxis);
            yAxis.Normalize();
            xAxis = Vector.Cross(yAxis, zAxis);
        }
        return new Matrix3(xAxis.X, yAxis.X, zAxis.X, xAxis.Y, yAxis.Y, zAxis.Y, xAxis.Z, yAxis.Z, zAxis.Z);
    }

    public static Matrix3 FromYawPitchRoll(in Vector angles)
    {
        Matrix3 orientation = Matrix3.Identity;

        Matrix3 rotation = default;
        if (global::System.Math.Abs(angles.Y) > 0.01)
        {
            rotation.ComposeRotation(Yaw, angles.Y);
            orientation = orientation * rotation;
        }
        if (global::System.Math.Abs(angles.X) > 0.01)
        {
            rotation.ComposeRotation(Pitch, angles.X);
            orientation = orientation * rotation;
        }
        if (global::System.Math.Abs(angles.Z) > 0.01)
        {
            rotation.ComposeRotation(Roll, angles.Z);
            orientation = orientation * rotation;
        }
        return orientation;
    }

    public static Matrix3 FromEulerAngles(in Vector angles)
    {
        Vector radians = angles * (MathConstants.Pi / 180.0f);
        double sinX = global::System.Math.Sin(radians.X);
        double cosX = global::System.Math.Cos(radians.X);
        double sinY = global::System.Math.Sin(radians.Y);
        double cosY = global::System.Math.Cos(radians.Y);
        double sinZ = global::System.Math.Sin(radians.Z);
        double cosZ = global::System.Math.Cos(radians.Z);
        float sinXSinY = (float)(sinX * sinY);
        float cosXSinZ = (float)(cosX * sinZ);
        float cosXCosZ = (float)(cosX * cosZ);

        Matrix3 orientation = new Matrix3();
        orientation.M00 = (float)(cosY * cosZ);
        orientation.M01 = (float)(sinXSinY * cosZ - cosXSinZ);
        orientation.M02 = (float)(cosXCosZ * sinY + sinX * sinZ);
        orientation.M10 = (float)(cosY * sinZ);
        orientation.M11 = (float)(sinXSinY * sinZ + cosXCosZ);
        orientation.M12 = (float)(cosXSinZ * sinY - sinX * cosZ);
        orientation.M20 = (float)(-sinY);
        orientation.M21 = (float)(cosY * sinX);
        orientation.M22 = (float)(cosY * cosX);
        return orientation;
    }

    internal const uint Pitch = 0;

    internal const uint Yaw = 1;

    internal const uint Roll = 2;
}
