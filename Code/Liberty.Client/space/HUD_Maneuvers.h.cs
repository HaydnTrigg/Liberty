
namespace Liberty.Client;

public partial class Maneuver
{
    public string nickname { get; set => field = Text.Fit(value, 31); } = "";
    public string iconName { get; set => field = Text.Fit(value, 127); } = "";
    public string litIconName { get; set => field = Text.Fit(value, 127); } = "";
    public int toolTip;
    public int toolTip2;
    public int key;
    public int behavior;
    public bool running;
    public ButtonIcon? icon;
    public ButtonIcon? litIcon;
}

public partial class HUD_Maneuvers : WinControl, HUDItem, Event.Handler, IObjAffect.RequestCB
{
    public ButtonControl?[] buttons = new ButtonControl?[4];
    public StdVector<Maneuver> maneuvers = new(() => new Maneuver());
    public int requestState;
    public Watcher<IObjRW> formationTarget = new();
    public float trailDistance;
    public int unknown3B0;
    public int frameCount;
    public StaticControl? frame;
    public StaticControl? tab;
    public int tabModel;
    public ButtonControl? cruiseButton;
    public WinSize frameSize = new();
    public WinSize tabSize = new();
    public float throttleRate;

    public HUDItem_State HUDItem_state { get; } = new();
}

public static partial class Globals
{
    public static HUD_Maneuvers? hudManeuvers;
}
