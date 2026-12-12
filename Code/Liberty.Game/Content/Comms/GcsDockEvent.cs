using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsDockEvent : GcsCommEvent
{
    public GcsDockEvent(SystemInfo? system) : base(system, 0, 0)
    {
        DockIndex = -1;
        DockType = 0;
        Response = 5;
        Cleared = false;
    }

    public GcsDockEvent(SystemInfo? system, uint target, uint ship, int response) : base(system, target, ship)
    {
        DockIndex = -1;
        DockType = 0;
        this.Response = response;
        Cleared = false;
    }

    public override int GetEventType()
    {
        return 2;
    }

    public int DockIndex;

    public int DockType;

    public int Response;

    public bool Cleared;
}
