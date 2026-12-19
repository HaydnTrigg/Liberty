using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public class Csys
{
    public void SetIdentity()
    {
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Orientation = Matrix3.Identity;
    }

    public void Initialize(in Vector position, in Matrix3 orientation)
    {
        Position = position;
        Orientation = orientation;
    }

    public Transform GetTransform()
    {
        return new Transform(Orientation, Position);
    }

    public void SetTransform(in Transform transform)
    {
        Position = transform.Translation;
        Orientation = transform.Orientation;
    }

    public Vector Position;
    public Matrix3 Orientation;

    public void CopyFrom(Csys other)
    {
        Position = other.Position;
        Orientation = other.Orientation;
    }

    public Vector TransformFromFrame(in Vector position)
    {
        return Orientation * position + Position;
    }

    public Matrix3 TransformFromFrame(in Matrix3 orientation)
    {
        return Orientation * orientation;
    }

    public Csys TransformFromFrame(Csys frame)
    {
        Csys result = new Csys();
        result.Position = Orientation * frame.Position + Position;
        result.Orientation = Orientation * frame.Orientation;
        return result;
    }

    public Vector TransformToFrame(in Vector position)
    {
        return Matrix3.TransposeMultiply(Orientation, position - Position);
    }

    public Matrix3 TransformToFrame(in Matrix3 orientation)
    {
        return Orientation.Transpose() * orientation;
    }

    public Csys TransformToFrame(Csys frame)
    {
        Csys result = new Csys();
        result.Position = Matrix3.TransposeMultiply(Orientation, frame.Position - Position);
        result.Orientation = Orientation.Transpose() * frame.Orientation;
        return result;
    }

    public Csys GetInverse()
    {
        Csys result = new Csys();
        result.Position = -Matrix3.TransposeMultiply(Orientation, Position);
        result.Orientation = Orientation.Transpose();
        return result;
    }

    public static Csys Multiply(Csys frame, Csys placed)
    {
        return frame.TransformFromFrame(placed);
    }

    public static Csys FromEngineInstance(EngineInstance? instance)
    {
        Csys csys = new Csys();
        csys.SetTransform(instance?.Transform ?? Transform.Identity);
        return csys;
    }

    public static Csys Interpolate(Csys start, Csys end, float fraction)
    {
        Csys result = new Csys();
        result.Position = (end.Position - start.Position) * fraction + start.Position;
        result.Orientation = new Matrix3(Quaternion.Slerp(new Quaternion(start.Orientation), new Quaternion(end.Orientation), fraction));
        return result;
    }
}
