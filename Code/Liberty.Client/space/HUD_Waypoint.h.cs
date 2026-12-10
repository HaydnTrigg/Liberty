
namespace Liberty.Client;

public partial class HUD_Waypoint : WinControl, HUDItem
{
    public void remove_object()
    {
        if (solar.get() != null)
        {
            solar.get()!.set_vanished(true);
            solar.CopyFrom((GameObject?)null);
        }
    }

    public Watcher<GameObject> solar = new();
    public int solarCount;
    public float angle;
    public bool player;
    public int index;
    public float fade;
    public bool reached;
    public int number;
    public bool targeted;

    public HUDItem_State HUDItem_state { get; } = new();
}

public static partial class Globals
{
    public static HUD_Waypoint? hudWaypoint;
}
