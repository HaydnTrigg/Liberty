
namespace Liberty.Client;

public partial class Thorn_Light : Thorn_Component
{
    public override int get_instance()
    {
        return -1;
    }

    public void orient_light()
    {
        Matrix3 m = LookMatrixYup(orientation * direction);
        if (light.light != null)
        {
            light.light.set_orientation(m);
        }
    }

    public SceneLight? light;
    public int slot;
    public Matrix3 orientation;
    public Vector direction;
}

public partial class Thorn_LightReference : Thorn_Component
{
    public override void stop()
    {
        reference = null;
    }

    public override void SetPosition(Vector position)
    {
        if (reference != null)
        {
            reference.SetPosition(position);
            return;
        }
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        if (reference != null)
        {
            reference.SetOrientation(orientation);
            return;
        }
    }

    public new Thorn_Component? reference;
}
