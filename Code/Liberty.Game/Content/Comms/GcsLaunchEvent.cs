using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsLaunchEvent : GcsCommEvent
{
    public GcsLaunchEvent(SystemInfo? system) : base(system)
    {
    }

    public override int GetEventType()
    {
        return 3;
    }

    public int DockType;
}
