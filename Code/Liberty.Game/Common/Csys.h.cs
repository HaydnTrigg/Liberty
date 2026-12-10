
namespace Liberty.Game.Common;

public partial class Csys
{
    public Csys()
    {
    }

    public void set_identity()
    {
        pos = new Vector(0.0f, 0.0f, 0.0f);
        orient = Matrix3.Identity;
    }

    public void init(in Vector position, in Matrix3 orientation)
    {
        pos = position;
        orient = orientation;
    }

    public Transform get_transform()
    {
        return new Transform(orient, pos);
    }

    public void set_transform(in Transform transform)
    {
        pos = transform.Translation;
        orient = transform.Orientation;
    }

    public Vector pos;
    public Matrix3 orient;

    public Csys Clone()
    {
        Csys copy = new Csys();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(Csys other)
    {
        pos = other.pos;
        orient = other.orient;
    }
}
