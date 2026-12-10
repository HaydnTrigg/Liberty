using static Liberty.Game.Common.Csys_cpp;

namespace Liberty.Game.Common;

public partial class Csys
{
    public Vector trans_from_frame(in Vector position)
    {
        return orient * position + pos;
    }

    public Matrix3 trans_from_frame(in Matrix3 orientation)
    {
        return orient * orientation;
    }

    public Csys trans_from_frame(Csys frame)
    {
        Csys result = new Csys();
        result.pos = orient * frame.pos + pos;
        result.orient = orient * frame.orient;
        return result;
    }

    public Vector trans_to_frame(in Vector position)
    {
        return Matrix3.TransposeMultiply(orient, position - pos);
    }

    public Matrix3 trans_to_frame(in Matrix3 orientation)
    {
        return orient.Transpose() * orientation;
    }

    public Csys trans_to_frame(Csys frame)
    {
        Csys result = new Csys();
        result.pos = Matrix3.TransposeMultiply(orient, frame.pos - pos);
        result.orient = orient.Transpose() * frame.orient;
        return result;
    }

    public Csys get_inverse()
    {
        Csys result = new Csys();
        result.pos = -Matrix3.TransposeMultiply(orient, pos);
        result.orient = orient.Transpose();
        return result;
    }
}

public static partial class Globals
{
    public static Csys Multiply(Csys a, Csys b)
    {
        return a.trans_from_frame(b);
    }

    public static Csys Csys_identity()
    {
        Csys csys = new Csys();
        csys.set_identity();
        return csys;
    }

    public static Csys Csys_init(in Vector position, in Matrix3 orientation)
    {
        Csys csys = new Csys();
        csys.init(position, orientation);
        return csys;
    }

    public static Csys DALib_Engine_get_csys(int instance)
    {
        Csys csys = new Csys();
        csys.set_transform(DALib.Engine.GetTransform(instance));
        return csys;
    }

    public static void DALib_Engine_set_csys(int instance, Csys csys)
    {
        DALib.Engine.SetTransform(instance, csys.get_transform());
    }

    public static Csys Csys_interpolate(Csys a, Csys b, float t)
    {
        Csys result = new Csys();
        result.pos = (b.pos - a.pos) * t + a.pos;
        result.orient = new Matrix3(Quaternion.Slerp(new Quaternion(a.orient), new Quaternion(b.orient), t));
        return result;
    }

    public static float Csys_error(Csys a, Csys b)
    {
        Vector[] differences =
        {
            a.pos - b.pos,
            a.orient.GetI() - b.orient.GetI(),
            a.orient.GetJ() - b.orient.GetJ(),
            a.orient.GetK() - b.orient.GetK(),
        };

        float error = 0.0f;
        foreach (Vector difference in differences)
        {
            foreach (float component in new float[] { difference.X, difference.Y, difference.Z })
            {
                if (global::System.Math.Abs(component) > error)
                {
                    error = global::System.Math.Abs(component);
                }
            }
        }
        return error;
    }
}

internal static partial class Csys_cpp
{
}
