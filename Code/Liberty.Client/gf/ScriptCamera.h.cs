
namespace Liberty.Client;

public partial class Thorn_Camera : Thorn_Component
{
    public override int get_instance()
    {
        return -1;
    }

    public int index;
}

public partial class Thorn_CameraReference : Thorn_Component
{
    public override void stop()
    {
        reference = null;
    }

    public new Thorn_Component? reference;
}
