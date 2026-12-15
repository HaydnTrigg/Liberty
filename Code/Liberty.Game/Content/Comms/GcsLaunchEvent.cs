using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsLaunchEvent : GcsCommEvent
{
    public GcsLaunchEvent(SystemInfo? system) : base(system)
    {
    }

    public override GcsEventKind GetEventType()
    {
        return GcsEventKind.Launch;
    }

    public TerminalType DockType;
}
