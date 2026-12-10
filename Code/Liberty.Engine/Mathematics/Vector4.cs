namespace Liberty.Engine.Mathematics;

public struct Vector4
{
    public float X;
    public float Y;
    public float Z;
    public float W;

    public Vector4(float x, float y, float z, float w)
    {
        X = x;
        Y = y;
        Z = z;
        W = w;
    }

    public static Vector4 operator *(in Vector4 v, float s) => new(v.X * s, v.Y * s, v.Z * s, v.W * s);
}
