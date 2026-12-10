
namespace Liberty.Client;

public abstract partial class HUD_Target_Base : WinControl, HUDItem, ButtonMover, Event.Handler
{
    public GameObject? view_object()
    {
        return (GameObject?)viewObject.get();
    }

    public GameObject? watched_object()
    {
        return (GameObject?)HUDItem_state.target.get();
    }

    public static void set_control_offset(WinControl? control, in Vector offset)
    {
        control!.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);
    }

    public void frame_ship()
    {
        if (viewObject.get() != null)
        {
            InstanceBox box = new();
            ref readonly Transform frame = ref viewObject.get()!.get_transform();
            box.set(viewObject.get()!.get_index(), frame, false);
            box.get_sphere(ref center);
            float width = box.max.X - box.min.X;
            float depth = box.max.Z - box.min.Z;
            radius = (width > depth ? width : depth) * 0.5f;
        }
    }

    public float radius;
    public Vector center;
    public Watcher<IObjRW> viewObject = new();
    public CachedWire wire = new();
    public ushort pickedSubObj;
    public GameCamera camera = new();
    public bool viewSet;
    public Vector viewCenter;
    public float viewHalfWidth;
    public float viewHalfHeight;
    public WinControl? openButton;
    public WinControl? frameWindow;
    public bool shown;
    public Vector openPosition;

    public HUDItem_State HUDItem_state { get; } = new();

    public ButtonMover_State ButtonMover_state { get; } = new();

    public abstract bool handle(int @event);

    protected override void Destruct()
    {
        camera.Delete();
        wire.Delete();
        viewObject.Delete();
        Event.Handler.Destruct(this);
        base.Destruct();
        HUDItem_state.Delete();
    }
}

public static partial class Globals
{
    public const float HUD_WINDOW_MOVE_TIME = 0.3f;
}
