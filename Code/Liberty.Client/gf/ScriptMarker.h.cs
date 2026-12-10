
namespace Liberty.Client;

public partial class Thorn_Marker : Thorn_Component
{
    public override int get_instance()
    {
        return -1;
    }

    public Csys frame = new();
}

public partial class Thorn_MarkerReference : Thorn_Component
{
    public override void stop()
    {
        reference = null;
    }

    public override int get_instance()
    {
        if (reference != null)
        {
            return reference.get_instance();
        }
        return -1;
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

    public override void GetPosition(ref Vector position)
    {
        if (reference != null)
        {
            reference.GetPosition(ref position);
            return;
        }
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        if (reference != null)
        {
            reference.GetOrientation(ref orientation);
            return;
        }
    }

    public new Thorn_Component? reference;
}
