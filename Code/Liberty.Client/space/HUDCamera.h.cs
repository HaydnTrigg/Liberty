
namespace Liberty.Client;

public partial class HUDCamera : GameCamera, Event.Handler
{
    public override bool is_finished()
    {
        return target.get() == null;
    }

    public override int get_view_mode()
    {
        return 2;
    }

    public bool unknownFC;
    public bool unknownFD;
    public bool unknownFE;

    protected override void Destruct()
    {
        Event.Handler.Destruct(this);
        base.Destruct();
    }
}

public static partial class Globals
{
    public static float cameraShake = 0.0f;
}
