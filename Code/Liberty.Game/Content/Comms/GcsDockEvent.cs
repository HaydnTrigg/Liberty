using Liberty.Game.Content.Systems;
using Liberty.Game.Server;

namespace Liberty.Game.Content.Comms;

public class GcsDockEvent : GcsCommEvent
{
    public GcsDockEvent(SystemInfo? system) : base(system, ObjectId.None, ObjectId.None)
    {
        DockIndex = -1;
        Response = DockHostResponse.Dock;
    }

    public GcsDockEvent(SystemInfo? system, ObjectId target, ObjectId ship, DockHostResponse response) : base(system, target, ship)
    {
        DockIndex = -1;
        this.Response = response;
    }

    public override GcsEventKind GetEventType()
    {
        return GcsEventKind.Docking;
    }

    public int DockIndex;

    public TerminalType DockType;

    public DockHostResponse Response;

    public bool Cleared;
}
